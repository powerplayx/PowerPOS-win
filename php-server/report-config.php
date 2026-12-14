<?php
/**
 * PowerPOS win - online report configuration.
 *
 * Copy this file with report.php to your web server and edit the values below.
 * The report reads the pp_* tables that the Windows app's Upgrade sync creates.
 *
 * Every setting can also be supplied by an environment variable (useful for
 * Docker or when you do not want credentials inside the web root):
 *   PP_DB_DRIVER, PP_DB_HOST, PP_DB_PORT, PP_DB_NAME, PP_DB_USER,
 *   PP_DB_PASSWORD, PP_REPORT_PASSWORD
 */

return array(
    // 'mysql' for MariaDB/MySQL, 'pgsql' for PostgreSQL.
    'db_driver' => getenv('PP_DB_DRIVER') ?: 'mysql',
    'db_host' => getenv('PP_DB_HOST') ?: '127.0.0.1',
    'db_port' => (int) (getenv('PP_DB_PORT') ?: 3306),
    'db_name' => getenv('PP_DB_NAME') ?: 'local_powerpos_ent',
    'db_user' => getenv('PP_DB_USER') ?: 'deck',
    'db_password' => getenv('PP_DB_PASSWORD') ?: '0000',

    // Password needed to open report.php. Change it before publishing.
    'access_password' => getenv('PP_REPORT_PASSWORD') ?: 'change-me',

    // Heading shown on the page.
    'title' => 'PowerPOS online report',

    // Optional: allow read-only access without a password from these IPs.
    'trusted_ips' => array(),
);
