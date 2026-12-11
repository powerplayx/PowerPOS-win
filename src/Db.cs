using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace PowerPosWin
{
    /// <summary>Raised for any SQLite or data-layer failure.</summary>
    public class DataException : Exception
    {
        public DataException(string message) : base(message) { }
        public DataException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Thin, allocation-light wrapper over the SQLite engine that ships with
    /// Windows (winsqlite3.dll). No third-party packages and no internet needed.
    /// </summary>
    public sealed class Db : IDisposable
    {
        private static readonly IntPtr Transient = new IntPtr(-1);
        private IntPtr _db;
        private readonly object _gate = new object();
        private int _txDepth;
        private bool _disposed;

        public string DatabasePath { get; private set; }

        public Db(string path)
        {
            DatabasePath = path;
            string directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) System.IO.Directory.CreateDirectory(directory);
            int rc = Native.sqlite3_open_v2(Utf8z(path), out _db, 0x00000002 | 0x00000004 | 0x00010000, IntPtr.Zero);
            if (rc != 0)
            {
                string message = _db != IntPtr.Zero ? Marshal.PtrToStringAnsi(Native.sqlite3_errmsg(_db)) : "unknown error";
                if (_db != IntPtr.Zero) Native.sqlite3_close_v2(_db);
                _db = IntPtr.Zero;
                throw new DataException("Could not open the database: " + message);
            }
            Native.sqlite3_busy_timeout(_db, 5000);
            Exec("PRAGMA journal_mode=WAL;");
            Exec("PRAGMA foreign_keys=ON;");
            Exec("PRAGMA synchronous=NORMAL;");
        }

        public string EngineVersion
        {
            get { return Marshal.PtrToStringAnsi(Native.sqlite3_libversion()); }
        }

        public void Exec(string sql)
        {
            lock (_gate)
            {
                IntPtr error;
                int rc = Native.sqlite3_exec(_db, Utf8z(sql), IntPtr.Zero, IntPtr.Zero, out error);
                if (rc != 0)
                {
                    string message = error != IntPtr.Zero ? Marshal.PtrToStringAnsi(error) : Marshal.PtrToStringAnsi(Native.sqlite3_errmsg(_db));
                    if (error != IntPtr.Zero) Native.sqlite3_free(error);
                    throw new DataException(message);
                }
            }
        }

        public DbCommand Prepare(string sql)
        {
            lock (_gate)
            {
                IntPtr stmt;
                IntPtr tail;
                int rc = Native.sqlite3_prepare_v2(_db, Utf8z(sql), -1, out stmt, out tail);
                if (rc != 0) throw new DataException(ErrorMessage());
                return new DbCommand(this, stmt);
            }
        }

        public int Execute(string sql, params object[] args)
        {
            lock (_gate)
            {
                using (DbCommand command = Prepare(sql))
                {
                    command.BindAll(args);
                    command.StepToEnd();
                    return Native.sqlite3_changes(_db);
                }
            }
        }

        public List<Row> Query(string sql, params object[] args)
        {
            lock (_gate)
            {
                using (DbCommand command = Prepare(sql))
                {
                    command.BindAll(args);
                    List<Row> rows = new List<Row>();
                    int count = command.ColumnCount();
                    string[] names = new string[count];
                    for (int i = 0; i < count; i++) names[i] = command.ColumnName(i);
                    while (command.Step())
                    {
                        object[] values = new object[count];
                        for (int i = 0; i < count; i++) values[i] = command.ReadValue(i);
                        rows.Add(new Row(names, values));
                    }
                    return rows;
                }
            }
        }

        public Row QueryOne(string sql, params object[] args)
        {
            List<Row> rows = Query(sql, args);
            return rows.Count > 0 ? rows[0] : null;
        }

        public object Scalar(string sql, params object[] args)
        {
            Row row = QueryOne(sql, args);
            if (row == null) return null;
            return row.Values[0];
        }

        public long ScalarLong(string sql, params object[] args)
        {
            object value = Scalar(sql, args);
            return value == null ? 0L : Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        public double ScalarDouble(string sql, params object[] args)
        {
            object value = Scalar(sql, args);
            return value == null ? 0d : Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }

        public long LastInsertRowId
        {
            get { lock (_gate) { return Native.sqlite3_last_insert_rowid(_db); } }
        }

        public void Begin()
        {
            lock (_gate)
            {
                if (_txDepth == 0) Exec("BEGIN IMMEDIATE;");
                _txDepth++;
            }
        }

        public void Commit()
        {
            lock (_gate)
            {
                if (_txDepth <= 0) return;
                _txDepth--;
                if (_txDepth == 0) Exec("COMMIT;");
            }
        }

        public void Rollback()
        {
            lock (_gate)
            {
                if (_txDepth <= 0) return;
                _txDepth = 0;
                try { Exec("ROLLBACK;"); } catch (DataException) { }
            }
        }

        public void Transaction(Action work)
        {
            Begin();
            try
            {
                work();
                Commit();
            }
            catch
            {
                Rollback();
                throw;
            }
        }

        internal string ErrorMessage()
        {
            return Marshal.PtrToStringAnsi(Native.sqlite3_errmsg(_db));
        }

        private static byte[] Utf8z(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            byte[] terminated = new byte[bytes.Length + 1];
            Buffer.BlockCopy(bytes, 0, terminated, 0, bytes.Length);
            return terminated;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_db != IntPtr.Zero)
            {
                Native.sqlite3_close_v2(_db);
                _db = IntPtr.Zero;
            }
        }

        internal static class Native
        {
            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr sqlite3_libversion();

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_close_v2(IntPtr db);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_busy_timeout(IntPtr db, int milliseconds);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, out IntPtr errorMessage);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern void sqlite3_free(IntPtr pointer);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int byteCount, out IntPtr statement, out IntPtr tail);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_step(IntPtr statement);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_finalize(IntPtr statement);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_bind_text16(IntPtr statement, int index, IntPtr text, int byteCount, IntPtr destructor);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_bind_double(IntPtr statement, int index, double value);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_bind_int64(IntPtr statement, int index, long value);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_bind_null(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_column_count(IntPtr statement);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr sqlite3_column_name(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_column_type(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern long sqlite3_column_int64(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern double sqlite3_column_double(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr sqlite3_column_text16(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_column_bytes16(IntPtr statement, int index);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr sqlite3_errmsg(IntPtr db);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int sqlite3_changes(IntPtr db);

            [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
            internal static extern long sqlite3_last_insert_rowid(IntPtr db);
        }
    }

    public sealed class DbCommand : IDisposable
    {
        private static readonly IntPtr Transient = new IntPtr(-1);
        private readonly Db _db;
        private IntPtr _statement;
        private readonly List<IntPtr> _allocations = new List<IntPtr>();

        internal DbCommand(Db db, IntPtr statement)
        {
            _db = db;
            _statement = statement;
        }

        public void BindAll(object[] args)
        {
            if (args == null) return;
            for (int i = 0; i < args.Length; i++) Bind(i + 1, args[i]);
        }

        public void Bind(int index, object value)
        {
            if (value == null || value is DBNull)
            {
                Check(Db.Native.sqlite3_bind_null(_statement, index));
                return;
            }
            if (value is string)
            {
                IntPtr pointer = Marshal.StringToHGlobalUni((string)value);
                _allocations.Add(pointer);
                Check(Db.Native.sqlite3_bind_text16(_statement, index, pointer, -1, Transient));
                return;
            }
            if (value is bool)
            {
                Check(Db.Native.sqlite3_bind_int64(_statement, index, ((bool)value) ? 1 : 0));
                return;
            }
            if (value is double || value is float || value is decimal)
            {
                Check(Db.Native.sqlite3_bind_double(_statement, index, Convert.ToDouble(value, CultureInfo.InvariantCulture)));
                return;
            }
            if (value is DateTime)
            {
                string text = ((DateTime)value).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                Bind(index, text);
                return;
            }
            Check(Db.Native.sqlite3_bind_int64(_statement, index, Convert.ToInt64(value, CultureInfo.InvariantCulture)));
        }

        public bool Step()
        {
            int rc = Db.Native.sqlite3_step(_statement);
            if (rc == 100) return true;
            if (rc == 101) return false;
            throw new DataException(_db.ErrorMessage());
        }

        public void StepToEnd()
        {
            while (Step()) { }
        }

        public int ColumnCount()
        {
            return Db.Native.sqlite3_column_count(_statement);
        }

        public string ColumnName(int index)
        {
            IntPtr pointer = Db.Native.sqlite3_column_name(_statement, index);
            return pointer == IntPtr.Zero ? string.Empty : Marshal.PtrToStringAnsi(pointer);
        }

        public object ReadValue(int index)
        {
            switch (Db.Native.sqlite3_column_type(_statement, index))
            {
                case 1:
                    return Db.Native.sqlite3_column_int64(_statement, index);
                case 2:
                    return Db.Native.sqlite3_column_double(_statement, index);
                case 5:
                    return null;
                default:
                    IntPtr pointer = Db.Native.sqlite3_column_text16(_statement, index);
                    if (pointer == IntPtr.Zero) return null;
                    int bytes = Db.Native.sqlite3_column_bytes16(_statement, index);
                    return Marshal.PtrToStringUni(pointer, Math.Max(0, bytes / 2));
            }
        }

        private static void Check(int resultCode)
        {
            if (resultCode != 0) throw new DataException("SQLite bind failed (" + resultCode + ").");
        }

        public void Dispose()
        {
            if (_statement != IntPtr.Zero)
            {
                Db.Native.sqlite3_finalize(_statement);
                _statement = IntPtr.Zero;
            }
            foreach (IntPtr pointer in _allocations) Marshal.FreeHGlobal(pointer);
            _allocations.Clear();
        }
    }

    /// <summary>One result row with value helpers by column name.</summary>
    public sealed class Row
    {
        private readonly string[] _names;
        public object[] Values { get; private set; }

        internal Row(string[] names, object[] values)
        {
            _names = names;
            Values = values;
        }

        public object this[string column]
        {
            get
            {
                for (int i = 0; i < _names.Length; i++)
                {
                    if (string.Equals(_names[i], column, StringComparison.OrdinalIgnoreCase)) return Values[i];
                }
                throw new DataException("Unknown column '" + column + "'.");
            }
        }

        public bool IsNull(string column)
        {
            object value = this[column];
            return value == null;
        }

        public string Str(string column)
        {
            object value = this[column];
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public double Num(string column)
        {
            object value = this[column];
            return value == null ? 0d : Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }

        public long Int(string column)
        {
            object value = this[column];
            return value == null ? 0L : Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        public bool Bool(string column)
        {
            return Int(column) != 0;
        }

        public DateTime Date(string column)
        {
            string text = Str(column);
            DateTime parsed;
            if (DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)) return parsed;
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)) return parsed;
            return DateTime.MinValue;
        }
    }
}
