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
