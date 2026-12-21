# PowerPOS win

**Source:** [github.com/powerplayx/PowerPOS-win](https://github.com/powerplayx/PowerPOS-win)

An **offline Windows point-of-sale** that clones the design and core workflow of the PHP PowerPOS register page.
It is a native **.NET (WinForms)** application with a local **SQLite** database — no web server, no browser, no internet.

![Register](shots/ui-02-cart.png)

## Highlights

- **Light/dark theme** — switch from the login screen, or choose Dark theme in Shop settings and restart to apply.
- **Code 128 barcodes and QR** — product cards and the enlarged scan view draw standard Code 128 with quiet zones. In the scan view you can switch the product code between Code 128 bars and a QR code; the choice is remembered for the next scan.
- **Collapsible menu** — the topbar chevron shows or hides the left navigation; the register expands to use the full window.
- **Step colours** — Hold and Order more are blue, Print is purple, Charge is orange, Complete sale is green and Cancel is red.
- **Bill note** — every new order starts with **Bill #runno**; the run number advances with every new order, so blank notes become Bill #1, Bill #2, … A resumed held bill shows its saved note in a large box beside **Point of Sale**. The note clears when the bill is held, sold or cleared.
- **Login** — the sign-in screen shows the installed app version.
- **Register** — product grid with photos displayed fully (contained, not cropped), live stock badges, category chips, search and barcode scanning. Add an item with one click on its **+** button or a double-click on its picture.
- **Product editing** — administrators/managers can add products or edit description, barcode, category, unit, all three prices, cost, stock, low-stock level and the product photo. Choose a JPG, PNG or BMP in the editor to upload or replace the picture; the previous stored file is deleted unless another product shares it. Use **Manage products → Add product**, or hover a product card and click the pencil.
- **Delete products** — tick products in the product list and press **Delete selected**, or press **Delete** inside the product editor. Deletion keeps sales history but removes the product from the register and deletes its stored photo when not shared.
- **Reports** — today, 7-day, 30-day, this-month or a custom From/To date range, with a daily-revenue comparison chart (peak day and daily average highlighted), revenue, bills, items, average bill, payment mix, top products, daily totals and low stock. Export the report to CSV.
- **Categories** — add, rename and recolour categories, or delete one. Deleting a category also permanently deletes every product inside it and their stored product photos to free disk space; sales history is kept.
- **Cart** — type a quantity directly in the cart or use the steppers. Adding the same product again increases the existing line. Locked held-bill quantities stay fixed. Line totals, discount, service charge, VAT and live totals.
- **Pre-sale bill** — print the current order for the customer before payment from the current-order panel or the Take payment dialog; includes the shop logo, totals and PromptPay QR when configured.
- **Hold a bill with a short note** — the note is shown on the pending filmstrip and bill list.
- **Pending bills** — resume (items become locked "ordered" lines) or delete (managers/admins).
- **Checkout** — cash, card or QR/transfer; PromptPay QR for the exact total; cash received, quick-cash, change; sale note. **Order more** is available on the hold and payment dialogs and returns to the register with the current order intact. Cancelling a payment asks for confirmation and keeps the order in the cart.
- **Safe cancelling** — every Cancel button asks before discarding form changes, a held-order note, PromptPay settings, shop settings or a payment.
- **Safe item removal** — only an Administrator or Manager can clear the order or remove cart items; the controls are hidden for Cashier accounts. When allowed, removing an item or reducing quantity to zero asks for confirmation.
- **Receipt** — choose **80 mm thermal** or **A4 invoice** in the receipt window (the choice is remembered), then print to the Windows default printer or save a `.txt` copy. Both layouts carry the shop logo, totals and the PromptPay QR; long bills continue onto further A4 pages.
- **Sales** — today's revenue/bills/held bills and recent receipts, with CSV export.
- **Upgrade / online sync** — only administrators see the **Upgrade** menu; they can copy the shop's products, categories, sales and sale lines to an online **MariaDB** database. The dialog checks host, database and user before connecting (and the photo upload fields when that option is on), shows a progress bar and a scrollable log, and a green check appears on the top bar after a successful sync, with the last sync time on hover. **Config → Save settings…** writes a portable `settings.sync` file (see [settings.sync.example](settings.sync.example)) that a customer loads with **Config → Load settings…**, so nobody retypes the connection details. After a successful sync an **Export to ZIP** button appears and packs every product photo as `store/<shop>/<category>/<barcode>_<description>_<qty>_<unit>_<p1>_<p2>_<p3>.jpg`, ready to unzip into the web store. Enter host, database, user and password in **Upgrade**, test the connection, then sync; the port fills itself from the selected engine (default 3306) and can still be overridden. Tables are created as `pp_*` on the server and repeat syncs update existing rows. The connection details are remembered, and the password only when **Remember password** is ticked (encrypted for the Windows user).
- **Online report** — [`php-server/report.php`](php-server/report.php) (deployed on the web server, password protected) reads the synced `pp_*` tables and shows revenue, bills, average bill, items sold, stock value, low stock, sales by weekday in color-coded Monday-to-Sunday bars, famous items in a ring chart, a 12-month landscape bar comparison, daily sales, payment mix, category stock and recent sales for any shop and 7/30/90-day or all-time period.
- **Product photos to the web server** — deploy the small PHP endpoint in [`php-server/`](php-server/README.md) and Upgrade can also push each product photo to `store/<shop>/<category>/<barcode>_<description>_<qty>_<unit>_<p1>_<p2>_<p3>.jpg` (`_` is the separator, the description keeps its spaces). Unchanged photos are skipped by SHA-256, and the endpoint is protected by a shared key.
- **Photo import** — the exact PHP filename convention, including folder-per-category bulk import.
- **Shop settings** — name, address, receipt header/footer, currency, VAT, service charge, daily quota, negative stock, PromptPay account and shop logo upload. The dialog footer shows the app version.
- **Local accounts** — administrator, manager and cashier roles with price tiers.

## Requirements

- Windows 10 (1903 or newer) or Windows 11, 64-bit.
- .NET Framework 4.8 runtime (included with Windows 10/11).
- SQLite is provided by the Windows system library `winsqlite3.dll` — no installation or NuGet packages.

## Install with the MSI (recommended)

`PowerPOS-win-1.0.35.msi` is a standard Windows Installer package. Double-click it and approve the UAC
prompt; the installer wizard then installs to **`C:\Program Files\PowerPOS`**, creating that folder if
it does not exist.

The MSI:

- installs the application, fonts and demo menu machine-wide,
- creates desktop and Start Menu shortcuts,
- registers **Apps & features → PowerPOS win**,
- removes the old `Uninstall.exe` and old Apps & features entry left by earlier self-extracting EXE
  versions, so a broken EXE install can be replaced directly.

If an older **PowerPOS win** entry exists in Apps & features, uninstalling it first is still the
cleanest upgrade path.

Silent deployment from an elevated command prompt:

```bat
msiexec /i "PowerPOS-win-1.0.35.msi" /qn
```

Uninstall from **Apps & features**, or silently with:

```bat
msiexec /x "PowerPOS-win-1.0.35.msi" /qn
```

Windows Installer handles the Program Files permissions itself, so there is no custom extraction step
that can fail after copying files.

The installer also ships the **`php-server`** folder (PHP photo-upload endpoint and the online report)
in `C:\Program Files\PowerPOS\php-server`. Copy that folder to your web server when you use
**Upgrade → Sync**; see [php-server/README.md](php-server/README.md) for the two config files.

> **Shop data and Program Files:** the program is installed machine-wide, but the database and photos
> stay in the signed-in user's `%LOCALAPPDATA%\PowerPOS Win` so an unprivileged app can write to them.
> Use one Windows account for the register, or set `POWERPOS_DATA_DIR` to a shared folder for that
> account. If the app cannot write to LocalAppData (restricted Windows profile), it automatically falls
> back to `%APPDATA%\PowerPOS Win` or the temp folder instead of crashing.

## Run it without installing

Extract `PowerPOS-win-1.0.35.zip`, keep `assets` and `seed` next to `PowerPOS win.exe`, and double-click it.

Sign in with one of the demo accounts:

| Username | Password    | Role          | Price tier |
|----------|-------------|---------------|------------|
| admin    | admin123    | Administrator | 1          |
| manager  | manager123  | Manager       | 1          |
| cashier  | cashier123  | Cashier       | 1          |

On first start the app creates its database and imports the demo menu from `seed/`
(27 dishes across 7 categories) so the register is immediately usable.

## Daily workflow

1. Sign in.
2. Scan a barcode (USB scanners type + Enter) or type a name/barcode into the search field.
   Double-click a product card to add it; use the +/− stepper or type a quantity in the cart.
3. Optional: enter a **discount** (administrators and managers only).
4. Press **Hold** and type a short note such as `Table 5 · Somchai` — the order moves to Pending.
5. Press **Pending bills** (or F9) to resume a held order. Resumed items stay locked at their ordered time,
   which keeps the kitchen timeline intact.
6. Press **Charge** (or F8), choose Cash / Card / QR, enter the cash received if needed, then **Complete sale**.
7. The receipt opens automatically; print it or save a copy.

### Keyboard shortcuts

| Key | Action |
|-----|--------|
| F2  | Focus the search / scan box |
| F4  | Hold the current bill |
| F8  | Take payment |
| F9  | Open pending bills |
| Enter | In the search box: add the exact barcode (or the only match) |
| Esc | Close a dialog |

## Importing product photos

The app uses the **same filename format as the PHP app**:

```
barcode_description_qty_[unit_]price1_price2_price3.jpg
```

`_` is the separator character. The description is a **single** field — use spaces, never underscores, inside it.

Examples:

```
885100100001_Pad Thai_24_plate_89.00_95.00_105.00.jpg
885100100002_Green Curry_18__119.00_129.00_145.00.jpg
885100100003_Green Curry_18_119.00_129.00_145.00.jpg
```

Rules (identical to the PHP parser):

- `.jpg` or `.jpeg` only; 6 or 7 underscore-separated fields.
- `unit` may be empty or omitted entirely.
- Negative quantities are accepted; prices must be zero or positive.
- Barcode: letters, numbers, dots and dashes, 1–64 characters.
- Description: up to 190 characters, without underscores.

Ways to import:

- **Add JPG files** — files are added to the selected category.
- **Import a folder…** — each immediate sub-folder becomes a category (like `store/<shop>/<category>/` in the PHP app).
- **Drag & drop** files or a folder onto the dialog.

The image is copied and re-encoded into the local store (max 1600 px, JPEG quality 88, metadata stripped).
Matching products are updated (barcode + description); new products are created.

## Where the data lives

By default:

```
%LOCALAPPDATA%\PowerPOS Win\
  powerpos.db        SQLite database (WAL mode)
  store\             product photos
  exports\           saved receipts (.txt) and sales exports (.csv)
  error.log          only written if something goes wrong
```

To make the app **portable**, set the environment variable `POWERPOS_DATA_DIR` to a folder
(for example on a USB stick) before launching. All data then stays in that folder.

**Backup:** copy the whole `PowerPOS Win` folder (or your `POWERPOS_DATA_DIR` folder) while the app is closed.
Restoring is just copying it back.

## Not included (PHP server-only features)

The desktop app deliberately focuses on the register. These PHP features are **not** part of `PowerPOS win`:

- camera-based barcode scanning (use any USB/Bluetooth keyboard-wedge scanner),
- kitchen/network ticket printing, e-mailed receipts, A4 invoice layout,
- card/QR terminal integration (card and QR payments are recorded, not processed),
- multi-shop switching, user administration, reports beyond today's sales.

The core register, hold/pending workflow, checkout, receipt, sales list, product editing and photo import match the PHP page.

## Build from source

The project compiles with the C# compiler that ships with Windows — no SDK, NuGet or internet access needed:

```powershell
cd PowerPOS-Win
powershell -ExecutionPolicy Bypass -File build.ps1        # builds dist\PowerPOS win.exe + assets + seed
powershell -ExecutionPolicy Bypass -File build-msi.ps1    # builds PowerPOS-win-1.0.35.msi with WiX
powershell -ExecutionPolicy Bypass -File build.ps1 -Test  # also builds tests\SelfTest.exe
.\tests\SelfTest.exe                                      # 90 data-layer checks
```

`build-msi.ps1` downloads the official WiX 3.14 binaries into `build\wix` on first use (internet
required only for that download), generates the WiX source from `dist`, and links the MSI with the
Windows Installer wizard. The resulting `PowerPOS-win-<version>.msi` is self-contained.

Every build is published: the version in `version.json` is bumped (patch increments, and `1.0.99`
becomes `1.1.0`), the MSI, portable ZIP and source changes are committed and pushed to
[github.com/powerplayx/PowerPOS-win](https://github.com/powerplayx/PowerPOS-win), and
`tools/publish-release.ps1` creates the `v<version>` tag and GitHub Release with the MSI and ZIP
attached. Installers are git-ignored, so a release page is the only place they are published.

Source layout:

```
src/Db.cs            SQLite P/Invoke layer over winsqlite3.dll
src/Repo.cs          schema, auth, hold/resume, checkout, sales, import
src/ImageParser.cs   the barcode_description_qty_unit_price1_price2_price3 parser
src/Totals.cs        money, quantity and totals maths
src/OnlineSync.cs    pushes the local shop data to MariaDB
src/SyncDialog.cs    the Upgrade menu (host, database, user, password)
src/Theme.cs         design tokens, icons, logo, Code 128 renderer
src/Ui.cs            flat buttons, text fields, chips, dropdown, modal shell
src/PosView.cs       the register (catalog + cart)
src/ProductEditDialog.cs  product data and photo editor
src/ProductManagerDialog.cs  searchable product list
src/ReportsDialog.cs     sales/payment/stock reports
src/CategoryManagerDialog.cs  category list and photo cleanup
src/CategoryEditDialog.cs     category name/colour editor
src/*Dialog.cs       hold, pending, checkout, receipt, PromptPay QR, import, sales, settings
src/PreSaleBill.cs   customer pre-sale bill renderer and printer
src/PromptPay.cs     EMVCo PromptPay payload, CRC16 and QR rendering
src/MainForm.cs      sidebar, top bar and navigation
lib/QRCoder.dll      MIT QR encoder bundled with the app
lib/MySqlConnector.dll, lib/Npgsql.dll  MariaDB and PostgreSQL drivers (vendored, with their dependencies)
php-server/          PHP upload endpoint and online report for product photos (see php-server/README.md)
build-msi.ps1        generates WiX source from dist and builds the MSI
tools/ui-smoke.ps1   automated end-to-end UI smoke test (UI Automation)
tools/ui-product-photo-check.ps1  uploads, replaces and removes a product photo through the editor
tools/ui-scan-code-check.ps1  switches the scan view between Code 128 and QR
tools/ui-bill-note-check.ps1  holds two blank-note bills and checks Bill #1 / Bill #2
tools/ui-upgrade-check.ps1  opens Upgrade and tests a MariaDB connection
tools/simulate-sales.py  generates a 1,000-day sales database from the installed shop data
tests/SelfTest.cs    parser, totals, database, hold/resume and checkout tests
```

Design tokens (colours, radii, typography) are taken from the PHP app's `assets/css/app.css`
(`--brand: #ff5a2a`, `--bg: #f5f3ee`, `--navy: #101a25`, Sarabun/Inter family).

## Troubleshooting

- **"The application was unable to start" / winsqlite3 missing** — the app needs Windows 10 1903+ (64-bit).
- **Unexpected error** — check `error.log` in the data folder; the app also shows the path.
- **MSI installation blocked** — approve the UAC prompt (Program Files requires administrator rights).
  If an older **PowerPOS win** entry exists in Apps & features, uninstall it first. For diagnostics:
  `msiexec /i "PowerPOS-win-1.0.35.msi" /l*v msi.log`.
- **Receipt prints on the wrong paper** — the receipt is laid out for 80 mm thermal paper;
  set your receipt printer as the Windows default printer before clicking Print.
- **Forgot the demo password** — the seed accounts are fixed; for a production shop, replace the
  password hashes in the `users` table with a SQLite tool (PBKDF2 format) or use the demo admin to
  operate the register.
