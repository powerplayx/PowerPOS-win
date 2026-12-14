<?php
/**
 * PowerPOS win — image upload endpoint configuration.
 *
 * Copy this folder to your web server, for example /var/www/powerpos/php-server,
 * then change the token below to a long random string and set store_dir to the
 * folder that should receive store/<shop>/<category>/<product>.jpg.
 *
 * The Windows app sends: POST <upload.php>?shop=..&category=..&filename=..
 * with the raw JPEG body and the header X-PowerPOS-Key: <token>.
 */

return array(
    // Shared secret. Must match the "Photo upload key" in the Windows app.
    // Generate one with: php -r "echo bin2hex(random_bytes(24));"
    'token' => 'change-me-to-a-long-random-string',

    // Where product photos are written. Defaults to ./store next to this file.
    // For the PowerPOS PHP app set this to its existing store folder, e.g.
    // dirname(__DIR__) . '/store'.
    'store_dir' => __DIR__ . '/store',

    // Largest accepted JPEG, in bytes. The Windows app saves photos at a
    // maximum of 1600 px, which is normally well below 1 MB.
    'max_bytes' => 8 * 1024 * 1024,

    // Keep the shop and category path segments lowercase (recommended).
    'lowercase_segments' => true,
);
