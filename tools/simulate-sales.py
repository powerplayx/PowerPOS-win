#!/usr/bin/env python3
"""Create a PowerPOS database with 1,000 days of simulated sales.

The current shop, catalogue and users are copied from the installed PowerPOS
database.  Its historical sales are replaced with generated ones so the result
is a ready-to-use PowerPOS database:

* 1,000 consecutive days ending yesterday
* 1-1,000 bills per day
* 1-20 distinct products per bill, each with quantity 1-5
* completed sales, matching sale_items and per-day sale_counters entries

Run from the repository root:

    python tools/simulate-sales.py

Use --source / --output to generate a database from another PowerPOS file.
"""

from __future__ import annotations

import argparse
import os
import random
import sqlite3
import time
from datetime import date, timedelta
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path
from urllib.parse import quote

DAYS = 1000
BILLS_PER_DAY_MIN = 1
BILLS_PER_DAY_MAX = 1000
ITEMS_PER_BILL_MIN = 1
ITEMS_PER_BILL_MAX = 20
QTY_MIN = 1
QTY_MAX = 5
OPEN_SECONDS = 8 * 3600
CLOSE_SECONDS = 22 * 3600
PAYMENT_METHODS = ("cash", "card", "qr")

TRANSACTION_TABLES = (
    "sale_items",
    "sales",
    "stock_movements",
    "pending_bills",
    "sale_counters",
    "bill_runs",
)
SEQUENCE_TABLES = ("sales", "sale_items", "stock_movements", "pending_bills")
INDEXES = (
    (
        "idx_sales_shop_date",
        "CREATE INDEX IF NOT EXISTS idx_sales_shop_date ON sales(shop_id, created_at)",
    ),
    (
        "idx_sale_items_sale",
        "CREATE INDEX IF NOT EXISTS idx_sale_items_sale ON sale_items(sale_id)",
    ),
)

INSERT_SALE_SQL = """
INSERT INTO sales
    (id, shop_id, user_id, receipt_no, price_tier, subtotal, discount,
     service_charge, vat_amount, service_charge_percent, vat_percent, total,
     paid, change_amount, payment_method, status, note, customer_email, created_at)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
"""
INSERT_ITEM_SQL = """
INSERT INTO sale_items
    (id, sale_id, product_id, barcode, description, unit, qty, unit_price, line_total)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
"""
INSERT_COUNTER_SQL = """
INSERT INTO sale_counters (shop_id, sale_date, last_number) VALUES (?, ?, ?)
"""
CENT = Decimal("0.01")


def default_source_path() -> Path:
    local = os.environ.get("LOCALAPPDATA")
    if not local:
        local = str(Path.home() / "AppData" / "Local")
    return Path(local) / "PowerPOS Win" / "powerpos.db"


def parse_args(argv=None):
    parser = argparse.ArgumentParser(
        description="Create a PowerPOS database with simulated sales."
    )
    parser.add_argument(
        "--source",
        type=Path,
        default=default_source_path(),
        help="PowerPOS database whose shop, catalogue and users are copied",
    )
    parser.add_argument(
        "--output",
        type=Path,
        default=Path(__file__).resolve().parent.parent / "sim1000day.db",
        help="database file to write (default: sim1000day.db in the repo root)",
    )
    parser.add_argument(
        "--days",
        type=int,
        default=DAYS,
        help="number of full days before today to simulate (default: 1000)",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=1000,
        help="random seed, so the run can be reproduced (default: 1000)",
    )
    args = parser.parse_args(argv)
    if args.days < 1:
        parser.error("--days must be at least 1")
    return args


def connect_readonly(path: Path) -> sqlite3.Connection:
    uri = "file:" + quote(path.resolve().as_posix(), safe="/:") + "?mode=ro"
    connection = sqlite3.connect(uri, uri=True, timeout=30)
    connection.execute("PRAGMA query_only=ON")
    return connection


def receipt_prefix(code: str) -> str:
    prefix = "".join(
        character
        for character in (code or "").upper()
        if character.isalnum() or character == "-"
    ).strip("-")
    if len(prefix) > 24:
        prefix = prefix[:24]
    return prefix or "SHOP"


def price_to_cents(price) -> int:
    return int(
        (Decimal(str(price)) * 100).quantize(Decimal("1"), rounding=ROUND_HALF_UP)
    )


def calculate_totals(subtotal_cents: int, service_percent: Decimal, vat_percent: Decimal):
    """Mirror CartMath.Compute in src/Totals.cs (discount is always zero)."""
    service_cents = 0
    vat_cents = 0
    net = Decimal(subtotal_cents) / 100
    if service_percent:
        service = (net * service_percent / 100).quantize(CENT, rounding=ROUND_HALF_UP)
        service_cents = int(service * 100)
    if vat_percent:
        vat = (
            (net + Decimal(service_cents) / 100)
            * vat_percent
            / 100
        ).quantize(CENT, rounding=ROUND_HALF_UP)
        vat_cents = int(vat * 100)
    return service_cents, vat_cents, subtotal_cents + service_cents + vat_cents


def copy_database(source: Path, output: Path) -> None:
    """Copy using SQLite's backup API so a live WAL database is safe to read."""
    output.parent.mkdir(parents=True, exist_ok=True)
    for sidecar in ("", "-wal", "-shm", "-journal"):
        candidate = Path(str(output) + sidecar)
        if candidate.exists():
            candidate.unlink()
    source_connection = connect_readonly(source)
    try:
        destination = sqlite3.connect(str(output))
        try:
            source_connection.backup(destination)
        finally:
            destination.close()
    finally:
        source_connection.close()


def populate(
    db: sqlite3.Connection,
    shop_id: int,
    prefix: str,
    service_percent: Decimal,
    vat_percent: Decimal,
    users,
    products,
    start_day: date,
    days: int,
    rng: random.Random,
):
    max_items = min(ITEMS_PER_BILL_MAX, len(products))
    sale_id = 0
    item_id = 0
    total_bills = 0
    total_items = 0
    total_units = 0
    total_revenue_cents = 0
    started = time.perf_counter()

    for offset in range(days):
        day = start_day + timedelta(days=offset)
        day_text = day.isoformat()
        bill_count = rng.randint(BILLS_PER_DAY_MIN, BILLS_PER_DAY_MAX)
        seconds = [
            rng.randrange(OPEN_SECONDS, CLOSE_SECONDS) for _ in range(bill_count)
        ]
        seconds.sort()

        sale_rows = []
        item_rows = []
        for sequence, second_of_day in enumerate(seconds, 1):
            sale_id += 1
            item_count = rng.randint(ITEMS_PER_BILL_MIN, max_items)
            chosen = rng.sample(products, item_count)
            subtotal_cents = 0
            for product_id, barcode, description, unit, price_cents in chosen:
                qty = rng.randint(QTY_MIN, QTY_MAX)
                line_total_cents = price_cents * qty
                subtotal_cents += line_total_cents
                item_id += 1
                item_rows.append(
                    (
                        item_id,
                        sale_id,
                        product_id,
                        barcode,
                        description,
                        unit,
                        qty,
                        price_cents / 100.0,
                        line_total_cents / 100.0,
                    )
                )
                total_units += qty

            service_cents, vat_cents, total_cents = calculate_totals(
                subtotal_cents, service_percent, vat_percent
            )
            total_revenue_cents += total_cents
            total_bills += 1
            total_items += item_count

            hour, remainder = divmod(second_of_day, 3600)
            minute, second = divmod(remainder, 60)
            created_at = (
                f"{day_text} {hour:02d}:{minute:02d}:{second:02d}"
            )
            receipt_no = f"{prefix}-{day:%y%m%d}-{sequence:04d}"
            sale_rows.append(
                (
                    sale_id,
                    shop_id,
                    rng.choice(users),
                    receipt_no,
                    1,
                    subtotal_cents / 100.0,
                    0.0,
                    service_cents / 100.0,
                    vat_cents / 100.0,
                    float(service_percent),
                    float(vat_percent),
                    total_cents / 100.0,
                    total_cents / 100.0,
                    0.0,
                    rng.choice(PAYMENT_METHODS),
                    "completed",
                    "",
                    "",
                    created_at,
                )
            )

        db.execute("BEGIN IMMEDIATE")
        db.executemany(INSERT_SALE_SQL, sale_rows)
        db.executemany(INSERT_ITEM_SQL, item_rows)
        db.execute(INSERT_COUNTER_SQL, (shop_id, day_text, bill_count))
        db.execute("COMMIT")

        if (offset + 1) % 100 == 0 or offset + 1 == days:
            elapsed = time.perf_counter() - started
            print(
                f"  day {offset + 1:>4}/{days}  bills={total_bills:>7,}  "
                f"items={total_items:>8,}  elapsed={elapsed:6.1f}s",
                flush=True,
            )

    return total_bills, total_items, total_units, total_revenue_cents


def validate(
    path: Path,
    days: int,
    start_day: date,
    end_day: date,
    shop_id: int,
    expected_bills: int,
    expected_items: int,
) -> bool:
    connection = connect_readonly(path)
    failures = []

    def check(label, condition, detail=""):
        if condition:
            print(f"  OK   {label}")
        else:
            failures.append(label)
            print(f"  FAIL {label}" + (f"  -> {detail}" if detail else ""))

    try:
        check(
            "SQLite integrity check",
            connection.execute("PRAGMA integrity_check").fetchone()[0] == "ok",
        )
        foreign_keys = connection.execute("PRAGMA foreign_key_check").fetchall()
        check("foreign keys", not foreign_keys, str(foreign_keys[:5]))

        bills = connection.execute("SELECT COUNT(*) FROM sales").fetchone()[0]
        items = connection.execute("SELECT COUNT(*) FROM sale_items").fetchone()[0]
        check("bill count", bills == expected_bills, f"{bills:,} != {expected_bills:,}")
        check(
            "sale line count",
            items == expected_items,
            f"{items:,} != {expected_items:,}",
        )

        day_count, first_day, last_day = connection.execute(
            "SELECT COUNT(DISTINCT substr(created_at, 1, 10)), "
            "MIN(substr(created_at, 1, 10)), MAX(substr(created_at, 1, 10)) FROM sales"
        ).fetchone()
        check("distinct days", day_count == days, f"{day_count} != {days}")
        check(
            "date range",
            first_day == start_day.isoformat() and last_day == end_day.isoformat(),
            f"{first_day} .. {last_day}",
        )

        min_bills, max_bills = connection.execute(
            "SELECT MIN(c), MAX(c) FROM "
            "(SELECT COUNT(*) AS c FROM sales GROUP BY substr(created_at, 1, 10))"
        ).fetchone()
        check(
            "bills per day within 1-1000",
            min_bills >= BILLS_PER_DAY_MIN and max_bills <= BILLS_PER_DAY_MAX,
            f"{min_bills}..{max_bills}",
        )

        min_lines, max_lines = connection.execute(
            "SELECT MIN(c), MAX(c) FROM "
            "(SELECT COUNT(*) AS c FROM sale_items GROUP BY sale_id)"
        ).fetchone()
        check(
            "items per bill within 1-20",
            min_lines >= ITEMS_PER_BILL_MIN and max_lines <= ITEMS_PER_BILL_MAX,
            f"{min_lines}..{max_lines}",
        )

        min_qty, max_qty = connection.execute(
            "SELECT MIN(qty), MAX(qty) FROM sale_items"
        ).fetchone()
        check(
            "quantities within 1-5",
            min_qty >= QTY_MIN and max_qty <= QTY_MAX,
            f"{min_qty}..{max_qty}",
        )

        duplicate_receipts = connection.execute(
            "SELECT COUNT(*) FROM "
            "(SELECT receipt_no FROM sales GROUP BY receipt_no HAVING COUNT(*) > 1)"
        ).fetchone()[0]
        check("unique receipt numbers", duplicate_receipts == 0, str(duplicate_receipts))

        counter_days, counter_total = connection.execute(
            "SELECT COUNT(*), COALESCE(SUM(last_number), 0) "
            "FROM sale_counters WHERE shop_id = ?",
            (shop_id,),
        ).fetchone()
        check(
            "sale counters match bills",
            counter_days == days and counter_total == bills,
            f"days={counter_days}, last_numbers={counter_total}",
        )

        bad_totals = connection.execute(
            "SELECT COUNT(*) FROM sales WHERE "
            "ABS(total - (subtotal - discount + service_charge + vat_amount)) > 0.005"
        ).fetchone()[0]
        check("sale totals add up", bad_totals == 0, str(bad_totals))

        bad_lines = connection.execute(
            "SELECT COUNT(*) FROM sale_items "
            "WHERE ABS(line_total - unit_price * qty) > 0.005"
        ).fetchone()[0]
        check("line totals add up", bad_lines == 0, str(bad_lines))

        bad_subtotals = connection.execute(
            """
            SELECT COUNT(*) FROM (
                SELECT s.id
                FROM sales s
                JOIN sale_items si ON si.sale_id = s.id
                GROUP BY s.id
                HAVING ABS(s.subtotal - SUM(si.line_total)) > 0.005
            )
            """
        ).fetchone()[0]
        check("sale subtotals match lines", bad_subtotals == 0, str(bad_subtotals))

        orphan_sales = connection.execute(
            "SELECT COUNT(*) FROM sales s "
            "WHERE NOT EXISTS (SELECT 1 FROM sale_items si WHERE si.sale_id = s.id)"
        ).fetchone()[0]
        check("every bill has sale lines", orphan_sales == 0, str(orphan_sales))
    finally:
        connection.close()

    if failures:
        print(f"Validation failed: {len(failures)} check(s).")
        return False
    print("All validation checks passed.")
    return True


def main(argv=None):
    args = parse_args(argv)
    source = args.source.expanduser().resolve()
    output = args.output.expanduser().resolve()

    if source == output:
        raise SystemExit("Refusing to overwrite the source database.")
    if not source.is_file():
        raise SystemExit(f"Source database not found: {source}")
    if output.exists() and output.is_dir():
        raise SystemExit(f"Output path is a directory: {output}")

    end_day = date.today() - timedelta(days=1)
    start_day = date.today() - timedelta(days=args.days)
    print(f"Source: {source}")
    print(f"Output: {output}")
    print(
        f"Simulating {args.days:,} days: {start_day.isoformat()} "
        f"through {end_day.isoformat()} (seed {args.seed})"
    )

    copy_database(source, output)
    db = sqlite3.connect(str(output), isolation_level=None)
    try:
        db.execute("PRAGMA journal_mode=MEMORY")
        db.execute("PRAGMA synchronous=OFF")
        db.execute("PRAGMA temp_store=MEMORY")
        db.execute("PRAGMA cache_size=-262144")
        db.execute("PRAGMA foreign_keys=OFF")

        shop = db.execute(
            "SELECT id, code, vat_percent, service_charge_percent "
            "FROM shops ORDER BY id LIMIT 1"
        ).fetchone()
        if shop is None:
            raise SystemExit("The source database has no shop.")
        shop_id, shop_code, vat_value, service_value = shop
        users = [
            row[0]
            for row in db.execute(
                "SELECT id FROM users WHERE active = 1 ORDER BY id"
            )
        ]
        if not users:
            raise SystemExit("The source database has no active users.")
        product_rows = db.execute(
            "SELECT id, barcode, description, unit, price1 FROM products "
            "WHERE shop_id = ? AND active = 1 ORDER BY id",
            (shop_id,),
        ).fetchall()
        if not product_rows:
            raise SystemExit("The source database has no active products.")

        products = [
            (product_id, barcode, description, unit, price_to_cents(price1))
            for product_id, barcode, description, unit, price1 in product_rows
        ]
        service_percent = Decimal(str(service_value))
        vat_percent = Decimal(str(vat_value))
        prefix = receipt_prefix(shop_code)
        print(
            f"Shop #{shop_id} ({shop_code}): {len(products)} active products, "
            f"{len(users)} active users"
        )
        print(
            "Clearing old sales, stock history, pending bills and counters..."
        )
        db.execute("BEGIN IMMEDIATE")
        for table in TRANSACTION_TABLES:
            db.execute(f"DELETE FROM {table}")
        placeholders = ", ".join("?" for _ in SEQUENCE_TABLES)
        db.execute(
            f"DELETE FROM sqlite_sequence WHERE name IN ({placeholders})",
            SEQUENCE_TABLES,
        )
        db.execute("COMMIT")
        for name, _ in INDEXES:
            db.execute(f"DROP INDEX IF EXISTS {name}")

        print(
            "Generating bills: 1-1000 per day, 1-20 products per bill, "
            "quantity 1-5..."
        )
        bills, items, units, revenue_cents = populate(
            db,
            shop_id,
            prefix,
            service_percent,
            vat_percent,
            users,
            products,
            start_day,
            args.days,
            random.Random(args.seed),
        )

        print("Rebuilding sales indexes...")
        for _, statement in INDEXES:
            db.execute(statement)
        db.execute("PRAGMA journal_mode=DELETE")
        db.execute("PRAGMA foreign_keys=ON")
    finally:
        db.close()

    size_mb = output.stat().st_size / (1024 * 1024)
    print()
    print(f"Generated {output}")
    print(
        f"{bills:,} bills, {items:,} sale lines, {units:,} units sold, "
        f"revenue {revenue_cents / 100:,.2f} ({size_mb:,.1f} MB)"
    )
    print("Validating...")
    if not validate(
        output, args.days, start_day, end_day, shop_id, bills, items
    ):
        return 1
    print("Done.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
