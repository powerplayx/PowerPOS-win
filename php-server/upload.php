<?php
/**
 * PowerPOS win — receive a product photo and store it as
 *   <store_dir>/<shop>/<category>/<barcode>_<description>_<qty>_<unit>_<p1>_<p2>_<p3>.jpg
 *
 * Requests:
 *   GET  upload.php?ping=1   → {"ok":true,...} to test the token and folder
 *   POST upload.php?shop=powerpos&category=drinks&filename=...
 *        body: raw JPEG bytes
 *        header: X-PowerPOS-Key: <config token>
 *
 * Response: JSON {"ok":true,"path":"store/...","bytes":12345,"sha256":"...","skipped":false}
 */

header('Content-Type: application/json; charset=utf-8');
header('Cache-Control: no-store');

function respond($status, $payload)
{
    http_response_code($status);
    echo json_encode($payload, JSON_UNESCAPED_SLASHES | JSON_UNESCAPED_UNICODE);
    exit;
}

$config = require __DIR__ . '/config.php';
$token = isset($config['token']) ? (string) $config['token'] : '';
$storeDir = isset($config['store_dir']) ? rtrim((string) $config['store_dir'], "/\\") : __DIR__ . '/store';
$maxBytes = isset($config['max_bytes']) ? (int) $config['max_bytes'] : 8 * 1024 * 1024;
$lowercase = !isset($config['lowercase_segments']) || $config['lowercase_segments'];

$provided = isset($_SERVER['HTTP_X_POWERPOS_KEY']) ? (string) $_SERVER['HTTP_X_POWERPOS_KEY'] : '';
if ($token === '' || strpos($token, 'change-me') === 0) {
    respond(500, array('ok' => false, 'error' => 'Server token is not configured. Edit config.php.'));
}
if (!hash_equals($token, $provided)) {
    respond(401, array('ok' => false, 'error' => 'Unauthorized: check the photo upload key.'));
}

if (isset($_GET['ping'])) {
    $writable = is_dir($storeDir) ? is_writable($storeDir) : is_writable(dirname($storeDir));
    respond(200, array(
        'ok' => $writable,
        'service' => 'powerpos-image-upload',
        'version' => '1.0',
        'store_dir' => $storeDir,
        'writable' => (bool) $writable,
    ));
}

if (strtoupper($_SERVER['REQUEST_METHOD']) !== 'POST') {
    respond(405, array('ok' => false, 'error' => 'Use POST for uploads.'));
}

/** Keep only letters, digits, dashes and underscores; no path separators. */
function clean_segment($value, $fallback, $lowercase)
{
    $text = trim((string) $value);
    $text = preg_replace('/[^\p{L}\p{N}_-]+/u', '-', $text);
    $text = preg_replace('/-{2,}/', '-', (string) $text);
    $text = trim((string) $text, "-_");
    if ($text === '') {
        $text = $fallback;
    }
    if ($lowercase) {
        $text = function_exists('mb_strtolower') ? mb_strtolower($text, 'UTF-8') : strtolower($text);
    }
    return $text;
}

$shop = clean_segment(isset($_GET['shop']) ? $_GET['shop'] : '', 'shop', $lowercase);
$category = clean_segment(isset($_GET['category']) ? $_GET['category'] : '', 'uncategorized', $lowercase);

$filename = isset($_GET['filename']) ? (string) $_GET['filename'] : '';
$filename = basename(str_replace('\\', '/', $filename));
if ($filename === '' || !preg_match('/^[^\/\\\\:*?"<>|\x00-\x1F]{1,200}\.jpe?g$/i', $filename)) {
    respond(400, array('ok' => false, 'error' => 'Invalid filename. Use barcode_description_qty_unit_p1_p2_p3.jpg'));
}
if (substr(strtolower($filename), -4) !== '.jpg') {
    $filename = substr($filename, 0, -5) . '.jpg';
}

$body = file_get_contents('php://input');
$bytes = $body === false ? 0 : strlen($body);
if ($bytes === 0) {
    respond(400, array('ok' => false, 'error' => 'The request body is empty.'));
}
if ($bytes > $maxBytes) {
    respond(413, array('ok' => false, 'error' => 'The image is larger than ' . $maxBytes . ' bytes.'));
}

$info = @getimagesizefromstring($body);
if ($info === false || !isset($info[2]) || $info[2] !== IMAGETYPE_JPEG) {
    respond(415, array('ok' => false, 'error' => 'Only JPEG images are accepted.'));
}

$targetDir = $storeDir . DIRECTORY_SEPARATOR . $shop . DIRECTORY_SEPARATOR . $category;
if (!is_dir($targetDir) && !@mkdir($targetDir, 0775, true) && !is_dir($targetDir)) {
    respond(500, array('ok' => false, 'error' => 'Cannot create ' . $targetDir . '. Check folder permissions.'));
}
$realStore = realpath($storeDir);
$realTarget = realpath($targetDir);
if ($realStore === false || $realTarget === false || strpos($realTarget, $realStore) !== 0) {
    respond(500, array('ok' => false, 'error' => 'Refusing to write outside the store folder.'));
}

$target = $targetDir . DIRECTORY_SEPARATOR . $filename;
$sha = hash('sha256', $body);
$skipped = false;
if (is_file($target)) {
    $existing = @hash_file('sha256', $target);
    if ($existing === $sha) {
        $skipped = true;
    }
}

if (!$skipped) {
    $temp = $target . '.tmp-' . bin2hex(random_bytes(4));
    if (@file_put_contents($temp, $body) !== $bytes) {
        @unlink($temp);
        respond(500, array('ok' => false, 'error' => 'Could not write the image. Check disk space and permissions.'));
    }
    if (!@rename($temp, $target)) {
        @unlink($temp);
        respond(500, array('ok' => false, 'error' => 'Could not replace ' . $filename . '.'));
    }
    @chmod($target, 0644);
}

$relative = 'store/' . $shop . '/' . $category . '/' . $filename;
respond(200, array(
    'ok' => true,
    'path' => $relative,
    'bytes' => $bytes,
    'sha256' => $sha,
    'skipped' => $skipped,
));
