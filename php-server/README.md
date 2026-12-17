# php-server — receive product photos from PowerPOS win

A tiny PHP endpoint for the Windows app's **Upgrade → Upload product photos** step.
It writes each photo to the same folder convention as the PHP app:

```
store/<shop>/<category>/<barcode>_<description>_<qty>_<unit>_<p1>_<p2>_<p3>.jpg
```

`_` is the separator. The description keeps its spaces (never underscores), so a
product becomes e.g.

```
store/powerpos/drinks/885100100010_Fresh Lime Soda_46_glass_39.00_45.00_49.00.jpg
```

## Install

1. Copy this folder to the web server, e.g. `public_html/powerpos/php-server/`.
2. Edit `config.php`:
   - `token` — a long random string (`php -r "echo bin2hex(random_bytes(24));"`).
   - `store_dir` — where photos go. Default is `./store` next to `upload.php`.
     For the existing PowerPOS PHP app point it at that app's store folder:
     `'store_dir' => dirname(__DIR__) . '/store',`
   - `max_bytes` — 8 MB is plenty; the app saves 1600 px JPEGs.
3. Make the store folder writable by the web user:
   `chmod -R 775 store` (or `chown -R www-data:www-data store`).
4. In the Windows app open **Upgrade**, set:
   - **Photo upload URL**: `https://your-server/powerpos/php-server/upload.php`
   - **Photo upload key**: the same token as `config.php`
   - tick **Upload product photos**, then **Sync now**.

### Nginx

`.htaccess` does nothing under nginx. Add the equivalent rules:

```nginx
location ~* /php-server/store/.*\.(php|phtml|phar)$ { deny all; }
location ~* /php-server/config\.php$ { deny all; }
```

## Online report

`report.php` is a read-only dashboard for the data pushed by **Upgrade → Sync**
(the `pp_*` tables). It works with MariaDB and PostgreSQL.

1. Copy `report.php` and `report-config.php` next to `upload.php`.
2. Edit `report-config.php`:
   - `db_driver` — `mysql` (MariaDB/MySQL) or `pgsql` (PostgreSQL).
   - `db_host`, `db_port`, `db_name`, `db_user`, `db_password` — the same
     database the Windows app syncs to.
   - `access_password` — a password for the page; **change it** before
     publishing. `trusted_ips` can whitelist addresses instead.
   - Every value can also come from environment variables (`PP_DB_HOST`,
     `PP_DB_NAME`, `PP_DB_USER`, `PP_DB_PASSWORD`, `PP_REPORT_PASSWORD`, …),
     which keeps credentials out of the web root.
3. Open `report.php` in a browser and sign in.

What the page shows for the selected shop and period (7 / 30 / 90 days or all
time):

- revenue, bills, average bill, items sold, products, stock value, low-stock count;
- sales by day of week in color-coded Monday-to-Sunday bars;
- famous items by revenue as a ring chart;
- monthly comparison as landscape bars for the last 12 months;
- daily sales and payment mix tables;
- category stock summary;
- low-stock list and the 20 most recent sales;
- the last sync time reported by the Windows app.

The day-of-week and famous-items charts follow the selected period. The monthly
comparison always shows a rolling window of the last 12 calendar months, so it
stays useful even when the page is filtered to 7 or 30 days.

It is read-only (only `SELECT` queries), has a print stylesheet, and refuses to
run until the password is correct. `report-config.php` is denied by
`.htaccess`; under nginx add:

```nginx
location ~* /php-server/(config|report-config)\.php$ { deny all; }
```

> The report contains business data — publish it over HTTPS and change the
> default password.

## Endpoint

| Request | Purpose |
|---|---|
| `GET upload.php?ping=1` with `X-PowerPOS-Key` | Health check: returns `{"ok":true,"writable":true,...}` |
| `POST upload.php?shop=..&category=..&filename=..` with raw JPEG body and the same header | Stores or replaces one photo |

Responses are JSON. `200` means stored (or `"skipped":true` when the same bytes are
already there), `401` wrong key, `413` too large, `415` not a JPEG, `500` server
problem (permissions, token not configured).

Test from a shell:

```bash
KEY="paste-the-token"
curl -sS -H "X-PowerPOS-Key: $KEY" \
  "https://your-server/powerpos/php-server/upload.php?ping=1"
curl -sS -X POST -H "X-PowerPOS-Key: $KEY" -H "Content-Type: image/jpeg" \
  --data-binary "@Pad Thai.jpg" \
  "https://your-server/powerpos/php-server/upload.php?shop=powerpos&category=noodles&filename=885100100001_Pad%20Thai_24_plate_89.00_95.00_105.00.jpg"
```

## Notes

- The endpoints accept **JPEG only**; the Windows app already re-encodes photos.
- Files are written atomically (temp file + rename) and compared by SHA-256, so
  re-syncing does not rewrite unchanged photos.
- Path segments are sanitised to letters, digits, `-` and `_`; `..` cannot escape
  the store folder.
- Keep `config.php` out of version control when you deploy it with a real token,
  or change the token immediately after copying.
