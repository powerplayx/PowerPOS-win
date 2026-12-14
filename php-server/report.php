<?php
/**
 * PowerPOS win - online report for the data pushed by Upgrade Ã¢â€ â€™ Sync.
 *
 * Reads the pp_shops / pp_categories / pp_products / pp_sales / pp_sale_items
 * tables on MariaDB or PostgreSQL. Configure report-config.php first.
 */
declare(strict_types=1);
session_start();

$config = require __DIR__ . '/report-config.php';
$title = isset($config['title']) ? (string) $config['title'] : 'PowerPOS online report';
$accessPassword = isset($config['access_password']) ? (string) $config['access_password'] : '';

function e($value): string
{
    return htmlspecialchars((string) $value, ENT_QUOTES, 'UTF-8');
}

function money($value, string $symbol): string
{
    return $symbol . number_format((float) $value, 2);
}

function q(PDO $pdo, string $sql, array $params = array()): array
{
    $statement = $pdo->prepare($sql);
    $statement->execute($params);
    return $statement->fetchAll();
}

function one(PDO $pdo, string $sql, array $params = array()): array
{
    $rows = q($pdo, $sql, $params);
    return $rows ? $rows[0] : array();
}

function page_head(string $title): void
{
    echo '<!DOCTYPE html><html lang="en"><head><meta charset="utf-8">';
    echo '<meta name="viewport" content="width=device-width, initial-scale=1">';
    echo '<title>' . e($title) . '</title>';
    echo '<style>
        :root { --bg:#f5f3ee; --surface:#fff; --ink:#17212b; --muted:#7a838e; --line:#e7e3da; --brand:#ff5a2a; --green:#12856f; --amber:#b97808; --red:#c73f44; }
        * { box-sizing: border-box; }
        body { margin:0; font-family: "Segoe UI", Tahoma, sans-serif; background:var(--bg); color:var(--ink); font-size:14px; }
        header { background:#101a25; color:#fff; padding:18px 26px; display:flex; flex-wrap:wrap; gap:14px; align-items:center; justify-content:space-between; }
        header h1 { font-size:19px; margin:0; font-weight:600; }
        header .meta { color:#a4b1bf; font-size:12px; }
        main { padding:22px 26px 60px; max-width:1280px; margin:0 auto; }
        .toolbar { display:flex; flex-wrap:wrap; gap:10px; align-items:center; margin-bottom:18px; }
        .toolbar a, .toolbar button, .toolbar select { font:inherit; }
        .toolbar a { color:var(--brand); text-decoration:none; }
        .pill { background:var(--surface); border:1px solid var(--line); border-radius:999px; padding:6px 14px; color:var(--ink); text-decoration:none; }
        .pill.active { background:var(--brand); border-color:var(--brand); color:#fff; }
        select { border:1px solid var(--line); border-radius:8px; padding:7px 10px; background:var(--surface); }
        .cards { display:grid; grid-template-columns:repeat(auto-fit, minmax(170px, 1fr)); gap:12px; margin-bottom:20px; }
        .card { background:var(--surface); border:1px solid var(--line); border-radius:12px; padding:14px 16px; }
        .card .label { color:var(--muted); font-size:11.5px; text-transform:uppercase; letter-spacing:.4px; }
        .card .value { font-size:21px; font-weight:600; margin-top:6px; }
        .card .hint { color:var(--muted); font-size:11.5px; margin-top:4px; }
        .grid { display:grid; grid-template-columns:repeat(auto-fit, minmax(420px, 1fr)); gap:16px; }
        .panel { background:var(--surface); border:1px solid var(--line); border-radius:12px; padding:16px 18px; margin-bottom:16px; }
        .panel h2 { margin:0 0 10px; font-size:14.5px; font-weight:600; }
        .panel .sub { color:var(--muted); font-size:12px; margin:-6px 0 12px; }
        table { width:100%; border-collapse:collapse; font-size:13px; }
        th, td { text-align:left; padding:7px 6px; border-bottom:1px solid var(--line); }
        th { color:var(--muted); font-size:11.5px; text-transform:uppercase; letter-spacing:.3px; }
        td.num, th.num { text-align:right; }
        tr:last-child td { border-bottom:none; }
        .bar { height:8px; border-radius:4px; background:var(--brand); opacity:.75; }
        .bar-wrap { background:#efece5; border-radius:4px; overflow:hidden; }
        .empty { color:var(--muted); font-size:13px; padding:10px 0; }
        .warn { background:#fdf5e2; border:1px solid #ecd9a8; color:#7a5200; border-radius:10px; padding:11px 14px; margin-bottom:16px; font-size:13px; }
        .ok { background:#e7f6f1; border:1px solid #bfe6da; color:#0c6a58; border-radius:10px; padding:11px 14px; margin-bottom:16px; font-size:13px; }
        .muted { color:var(--muted); }
        .login { max-width:360px; margin:12vh auto; background:var(--surface); border:1px solid var(--line); border-radius:14px; padding:26px; }
        .login h1 { font-size:18px; margin:0 0 6px; }
        .login p { color:var(--muted); font-size:13px; margin:0 0 16px; }
        .login input { width:100%; padding:10px 12px; border:1px solid var(--line); border-radius:8px; font:inherit; margin-bottom:12px; }
        .login button { width:100%; padding:10px 12px; border:0; border-radius:8px; background:var(--brand); color:#fff; font:inherit; font-weight:600; cursor:pointer; }
        .error { color:var(--red); font-size:13px; margin-bottom:10px; }
        footer { color:var(--muted); font-size:12px; text-align:center; margin-top:22px; }
        @media print { header { background:#fff; color:#000; } .toolbar { display:none; } body { background:#fff; } .panel, .card { break-inside:avoid; } }
    </style></head><body>';
}

function render_login(string $title, string $error): void
{
    page_head($title);
    echo '<div class="login"><h1>' . e($title) . '</h1>';
    echo '<p>Enter the report password from report-config.php.</p>';
    if ($error !== '') echo '<div class="error">' . e($error) . '</div>';
    echo '<form method="post" action="report.php"><input type="password" name="password" placeholder="Password" autofocus>';
    echo '<button type="submit">Open report</button></form></div></body></html>';
}

function render_error(string $title, string $message): void
{
    page_head($title);
    echo '<main><div class="warn"><strong>Report unavailable.</strong><br>' . e($message) . '</div></main></body></html>';
}

if (isset($_GET['logout'])) {
    $_SESSION['pp_report_ok'] = false;
    session_destroy();
    header('Location: report.php');
    exit;
}

$remote = isset($_SERVER['REMOTE_ADDR']) ? (string) $_SERVER['REMOTE_ADDR'] : '';
$trusted = isset($config['trusted_ips']) && is_array($config['trusted_ips']) && in_array($remote, $config['trusted_ips'], true);
$loginError = '';
if (!$trusted && empty($_SESSION['pp_report_ok'])) {
    if ($_SERVER['REQUEST_METHOD'] === 'POST' && isset($_POST['password'])) {
        if ($accessPassword !== '' && hash_equals($accessPassword, (string) $_POST['password'])) {
            $_SESSION['pp_report_ok'] = true;
            header('Location: report.php');
            exit;
        }
        $loginError = 'Wrong password.';
    }
    render_login($title, $loginError);
    exit;
}

$driver = (isset($config['db_driver']) ? (string) $config['db_driver'] : 'mysql') === 'pgsql' ? 'pgsql' : 'mysql';
$host = isset($config['db_host']) ? (string) $config['db_host'] : '127.0.0.1';
$port = isset($config['db_port']) ? (int) $config['db_port'] : ($driver === 'pgsql' ? 5432 : 3306);
$database = isset($config['db_name']) ? (string) $config['db_name'] : '';
$dbUser = isset($config['db_user']) ? (string) $config['db_user'] : '';
$dbPassword = isset($config['db_password']) ? (string) $config['db_password'] : '';

$dsn = $driver === 'pgsql'
    ? 'pgsql:host=' . $host . ';port=' . $port . ';dbname=' . $database
    : 'mysql:host=' . $host . ';port=' . $port . ';dbname=' . $database . ';charset=utf8mb4';

try {
    $pdo = new PDO($dsn, $dbUser, $dbPassword, array(
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
    ));
} catch (Throwable $exception) {
    render_error($title, 'Cannot connect to the database: ' . $exception->getMessage() . '. Check report-config.php.');
    exit;
}

try {
    $shops = q($pdo, 'SELECT * FROM pp_shops ORDER BY name');
} catch (Throwable $exception) {
    render_error($title, 'No synced tables were found in ' . $database . '. Run Upgrade Ã¢â€ â€™ Sync now in the Windows app first.');
    exit;
}

if (!$shops) {
    render_error($title, 'The pp_shops table is empty. Run Upgrade Ã¢â€ â€™ Sync now in the Windows app first.');
    exit;
}

$shopCodes = array();
foreach ($shops as $row) $shopCodes[] = (string) $row['code'];
$shopCode = isset($_GET['shop']) ? (string) $_GET['shop'] : $shopCodes[0];
if (!in_array($shopCode, $shopCodes, true)) $shopCode = $shopCodes[0];

$shop = $shops[0];
foreach ($shops as $row) {
    if ((string) $row['code'] === $shopCode) { $shop = $row; break; }
}

$days = isset($_GET['days']) ? (int) $_GET['days'] : 30;
if (!in_array($days, array(0, 7, 30, 90), true)) $days = 30;
$from = $days > 0 ? date('Y-m-d', strtotime('-' . ($days - 1) . ' days')) : '';

$salesWhere = 'shop_code = ?';
$salesParams = array($shopCode);
$salesWhereAlias = 's.shop_code = ?';
$salesParamsAlias = array($shopCode);
if ($days > 0) {
    $salesWhere .= ' AND created_at >= ?';
    $salesParams[] = $from;
    $salesWhereAlias .= ' AND s.created_at >= ?';
    $salesParamsAlias[] = $from;
}

try {
    $totals = one($pdo, 'SELECT COUNT(*) AS bills, COALESCE(SUM(total), 0) AS revenue,
        COALESCE(SUM(subtotal), 0) AS subtotal, COALESCE(SUM(discount), 0) AS discount,
        COALESCE(SUM(service_charge), 0) AS service, COALESCE(SUM(vat_amount), 0) AS vat
        FROM pp_sales WHERE ' . $salesWhere, $salesParams);
    $sold = one($pdo, 'SELECT COALESCE(SUM(si.qty), 0) AS qty, COUNT(*) AS sale_lines
        FROM pp_sale_items si INNER JOIN pp_sales s ON s.shop_code = si.shop_code AND s.receipt_no = si.receipt_no
        WHERE ' . $salesWhereAlias, $salesParamsAlias);
    $catalogue = one($pdo, 'SELECT COUNT(*) AS products,
        COALESCE(SUM(CASE WHEN active = 1 THEN 1 ELSE 0 END), 0) AS active_products,
        COALESCE(SUM(qty), 0) AS stock_qty, COALESCE(SUM(qty * cost), 0) AS stock_value,
        COALESCE(SUM(CASE WHEN active = 1 AND qty <= low_stock_level THEN 1 ELSE 0 END), 0) AS low_stock
        FROM pp_products WHERE shop_code = ?', array($shopCode));
    $dayRows = array_reverse(q($pdo, 'SELECT substr(created_at, 1, 10) AS day, COUNT(*) AS bills,
        COALESCE(SUM(total), 0) AS total FROM pp_sales WHERE ' . $salesWhere . '
        GROUP BY substr(created_at, 1, 10) ORDER BY day DESC LIMIT 31', $salesParams));
    $paymentRows = q($pdo, 'SELECT payment_method, COUNT(*) AS bills, COALESCE(SUM(total), 0) AS total
        FROM pp_sales WHERE ' . $salesWhere . ' GROUP BY payment_method ORDER BY total DESC', $salesParams);
    $topRows = q($pdo, 'SELECT si.description, COALESCE(SUM(si.qty), 0) AS qty, COALESCE(SUM(si.line_total), 0) AS revenue
        FROM pp_sale_items si INNER JOIN pp_sales s ON s.shop_code = si.shop_code AND s.receipt_no = si.receipt_no
        WHERE ' . $salesWhereAlias . ' GROUP BY si.description ORDER BY revenue DESC LIMIT 10', $salesParamsAlias);
    $categoryRows = q($pdo, 'SELECT category_name, COUNT(*) AS products, COALESCE(SUM(qty), 0) AS qty,
        COALESCE(SUM(qty * cost), 0) AS stock_value FROM pp_products WHERE shop_code = ?
        GROUP BY category_name ORDER BY stock_value DESC, category_name ASC', array($shopCode));
    $lowRows = q($pdo, 'SELECT description, unit, qty, low_stock_level FROM pp_products
        WHERE shop_code = ? AND active = 1 AND qty <= low_stock_level ORDER BY qty ASC LIMIT 20', array($shopCode));
    $recentRows = q($pdo, 'SELECT receipt_no, created_at, total, payment_method, cashier_name, note
        FROM pp_sales WHERE ' . $salesWhere . ' ORDER BY created_at DESC, receipt_no DESC LIMIT 20', $salesParams);
} catch (Throwable $exception) {
    render_error($title, 'The report query failed: ' . $exception->getMessage());
    exit;
}

$symbol = isset($shop['currency']) && $shop['currency'] !== '' ? (string) $shop['currency'] : 'Ã Â¸Â¿';
$bills = (int) ($totals['bills'] ?? 0);
$revenue = (float) ($totals['revenue'] ?? 0);
$average = $bills > 0 ? $revenue / $bills : 0.0;
$itemsSold = (float) ($sold['qty'] ?? 0);
$maxDay = 0.0;
foreach ($dayRows as $row) $maxDay = max($maxDay, (float) $row['total']);
$maxPayment = 0.0;
foreach ($paymentRows as $row) $maxPayment = max($maxPayment, (float) $row['total']);
$period = $days > 0 ? 'Last ' . $days . ' days (from ' . $from . ')' : 'All synced history';

page_head($title);
echo '<header><div><h1>' . e($title) . '</h1>';
echo '<div class="meta">' . e($shop['name']) . ' Ã‚Â· ' . e($period) . '</div></div>';
echo '<div class="meta">Last sync: ' . e($shop['synced_at']) . ' Ã‚Â· <a href="report.php?logout=1" style="color:#ffb199;text-decoration:none">Sign out</a></div></header>';

echo '<main>';
echo '<div class="toolbar">';
echo '<strong style="margin-right:6px">Shop</strong><select onchange="location.href=\'report.php?shop=\'+encodeURIComponent(this.value)+\'&days=' . $days . '\'">';
foreach ($shops as $row) {
    $selected = (string) $row['code'] === $shopCode ? ' selected' : '';
    echo '<option value="' . e($row['code']) . '"' . $selected . '>' . e($row['name']) . ' (' . e($row['code']) . ')</option>';
}
echo '</select>';
echo '<strong style="margin-left:10px;margin-right:6px">Period</strong>';
foreach (array(7 => '7 days', 30 => '30 days', 90 => '90 days', 0 => 'All time') as $value => $label) {
    $active = $days === $value ? ' active' : '';
    echo '<a class="pill' . $active . '" href="report.php?shop=' . urlencode($shopCode) . '&days=' . $value . '">' . e($label) . '</a>';
}
echo '</div>';

if ($bills === 0) {
    echo '<div class="warn">No sales were synced for this period. The catalogue below is still up to date from the last sync.</div>';
}

echo '<div class="cards">';
$cards = array(
    array('Revenue', money($revenue, $symbol), $bills . ' bill' . ($bills === 1 ? '' : 's') . ' Ã‚Â· ' . $period),
    array('Average bill', money($average, $symbol), 'Revenue ÃƒÂ· bills'),
    array('Items sold', number_format($itemsSold, 0), (int) ($sold['sale_lines'] ?? 0) . ' sale line(s)'),
    array('Products', number_format((int) ($catalogue['active_products'] ?? 0), 0), (int) ($catalogue['products'] ?? 0) . ' total, incl. inactive'),
    array('Stock value', money((float) ($catalogue['stock_value'] ?? 0), $symbol), number_format((float) ($catalogue['stock_qty'] ?? 0), 0) . ' units on hand'),
    array('Low stock', number_format((int) ($catalogue['low_stock'] ?? 0), 0), 'At or below the low-stock level'),
);
foreach ($cards as $card) {
    echo '<div class="card"><div class="label">' . e($card[0]) . '</div><div class="value">' . e($card[1]) . '</div><div class="hint">' . e($card[2]) . '</div></div>';
}
echo '</div>';

echo '<div class="grid">';

echo '<div class="panel"><h2>Sales by day</h2><div class="sub">' . e($period) . '</div>';
if (!$dayRows) {
    echo '<div class="empty">No sales in this period.</div>';
} else {
    echo '<table><thead><tr><th>Day</th><th class="num">Bills</th><th class="num">Revenue</th><th style="width:35%"></th></tr></thead><tbody>';
    foreach ($dayRows as $row) {
        $width = $maxDay > 0 ? max(2, (int) round(((float) $row['total'] / $maxDay) * 100)) : 0;
        echo '<tr><td>' . e(substr((string) $row['day'], 0, 10)) . '</td><td class="num">' . (int) $row['bills'] . '</td><td class="num">' . e(money((float) $row['total'], $symbol)) . '</td>';
        echo '<td><div class="bar-wrap"><div class="bar" style="width:' . $width . '%"></div></div></td></tr>';
    }
    echo '</tbody></table>';
}
echo '</div>';

echo '<div class="panel"><h2>Payment mix</h2><div class="sub">' . e($period) . '</div>';
if (!$paymentRows) {
    echo '<div class="empty">No payments in this period.</div>';
} else {
    echo '<table><thead><tr><th>Method</th><th class="num">Bills</th><th class="num">Total</th><th style="width:35%"></th></tr></thead><tbody>';
    foreach ($paymentRows as $row) {
        $method = (string) $row['payment_method'];
        $label = $method === '' ? 'cash' : $method;
        $width = $maxPayment > 0 ? max(2, (int) round(((float) $row['total'] / $maxPayment) * 100)) : 0;
        echo '<tr><td>' . e(ucfirst($label)) . '</td><td class="num">' . (int) $row['bills'] . '</td><td class="num">' . e(money((float) $row['total'], $symbol)) . '</td>';
        echo '<td><div class="bar-wrap"><div class="bar" style="width:' . $width . '%"></div></div></td></tr>';
    }
    echo '</tbody></table>';
}
echo '</div>';

echo '<div class="panel"><h2>Top products</h2><div class="sub">By revenue Ã‚Â· ' . e($period) . '</div>';
if (!$topRows) {
    echo '<div class="empty">No product sales in this period.</div>';
} else {
    echo '<table><thead><tr><th>Product</th><th class="num">Qty</th><th class="num">Revenue</th></tr></thead><tbody>';
    foreach ($topRows as $row) {
        echo '<tr><td>' . e($row['description']) . '</td><td class="num">' . e(number_format((float) $row['qty'], 0)) . '</td><td class="num">' . e(money((float) $row['revenue'], $symbol)) . '</td></tr>';
    }
    echo '</tbody></table>';
}
echo '</div>';

echo '<div class="panel"><h2>Categories</h2><div class="sub">Catalogue snapshot from the last sync</div>';
if (!$categoryRows) {
    echo '<div class="empty">No synced products.</div>';
} else {
    echo '<table><thead><tr><th>Category</th><th class="num">Products</th><th class="num">Stock qty</th><th class="num">Stock value</th></tr></thead><tbody>';
    foreach ($categoryRows as $row) {
        $name = (string) $row['category_name'];
        if ($name === '') $name = 'Uncategorised';
        echo '<tr><td>' . e($name) . '</td><td class="num">' . (int) $row['products'] . '</td><td class="num">' . e(number_format((float) $row['qty'], 0)) . '</td><td class="num">' . e(money((float) $row['stock_value'], $symbol)) . '</td></tr>';
    }
    echo '</tbody></table>';
}
echo '</div>';

echo '<div class="panel"><h2>Low stock</h2><div class="sub">Active products at or below their low-stock level</div>';
if (!$lowRows) {
    echo '<div class="empty">Nothing is low on stock.</div>';
} else {
    echo '<table><thead><tr><th>Product</th><th class="num">Qty</th><th class="num">Low level</th></tr></thead><tbody>';
    foreach ($lowRows as $row) {
        $unit = (string) $row['unit'];
        echo '<tr><td>' . e($row['description']) . '</td><td class="num">' . e(number_format((float) $row['qty'], 0)) . ($unit !== '' ? ' ' . e($unit) : '') . '</td><td class="num">' . e(number_format((float) $row['low_stock_level'], 0)) . '</td></tr>';
    }
    echo '</tbody></table>';
}
echo '</div>';

echo '<div class="panel"><h2>Recent sales</h2><div class="sub">' . e($period) . '</div>';
if (!$recentRows) {
    echo '<div class="empty">No synced sales in this period.</div>';
} else {
    echo '<table><thead><tr><th>Receipt</th><th>Date</th><th>Cashier</th><th>Payment</th><th class="num">Total</th></tr></thead><tbody>';
    foreach ($recentRows as $row) {
        $method = (string) $row['payment_method'];
        echo '<tr><td>' . e($row['receipt_no']) . '</td><td>' . e(substr((string) $row['created_at'], 0, 16)) . '</td><td>' . e($row['cashier_name']) . '</td><td>' . e(ucfirst($method === '' ? 'cash' : $method)) . '</td><td class="num">' . e(money((float) $row['total'], $symbol)) . '</td></tr>';
    }
    echo '</tbody></table>';
}
echo '</div>';

echo '</div>';
echo '<footer>Generated ' . e(date('Y-m-d H:i')) . ' Ã‚Â· PowerPOS win online report Ã‚Â· read-only</footer>';
echo '</main></body></html>';

