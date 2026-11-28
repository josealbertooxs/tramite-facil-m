using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace TramiteFacil
{
    public class PgClient
    {
        private const int CONNECTION_OK = 0;
        private const int PGRES_COMMAND_OK = 1;
        private const int PGRES_TUPLES_OK = 2;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr PQconnectdb(IntPtr conninfo);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int PQstatus(IntPtr conn);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void PQfinish(IntPtr conn);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr PQerrorMessage(IntPtr conn);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr PQexecParams(
            IntPtr conn,
            IntPtr command,
            int nParams,
            IntPtr paramTypes,
            IntPtr[] paramValues,
            IntPtr paramLengths,
            IntPtr paramFormats,
            int resultFormat);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int PQresultStatus(IntPtr res);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr PQresultErrorMessage(IntPtr res);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void PQclear(IntPtr res);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int PQntuples(IntPtr res);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int PQnfields(IntPtr res);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr PQfname(IntPtr res, int fieldNum);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int PQgetisnull(IntPtr res, int tupNum, int fieldNum);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr PQgetvalue(IntPtr res, int tupNum, int fieldNum);

        [DllImport("libpq.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint PQftype(IntPtr res, int fieldNum);

        private readonly string _connString;
        private static bool _dllDirConfigured = false;
        private static readonly object _initLock = new object();

        public PgClient(string pgBinDir, string connString)
        {
            _connString = connString;
            lock (_initLock)
            {
                if (!_dllDirConfigured && !string.IsNullOrEmpty(pgBinDir) && Directory.Exists(pgBinDir))
                {
                    SetDllDirectory(pgBinDir);
                    _dllDirConfigured = true;
                }
            }
        }

        private static IntPtr AllocUtf8(string value)
        {
            if (value == null) return IntPtr.Zero;
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            IntPtr ptr = Marshal.AllocHGlobal(bytes.Length + 1);
            Marshal.Copy(bytes, 0, ptr, bytes.Length);
            Marshal.WriteByte(ptr, bytes.Length, 0);
            return ptr;
        }

        private static string ReadUtf8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return string.Empty;
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0) len++;
            if (len == 0) return string.Empty;
            byte[] bytes = new byte[len];
            Marshal.Copy(ptr, bytes, 0, len);
            return Encoding.UTF8.GetString(bytes);
        }

        private static object ConvertFieldValue(string raw, uint oid)
        {
            if (oid == 16) // bool
            {
                return raw == "t" || raw == "true" || raw == "1";
            }
            if (oid == 20 || oid == 21 || oid == 23) // int8, int2, int4
            {
                long lv;
                if (long.TryParse(raw, out lv)) return lv;
            }
            if (oid == 700 || oid == 701 || oid == 1700) // float4, float8, numeric
            {
                double dv;
                if (double.TryParse(raw, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out dv))
                    return dv;
            }
            if (oid == 114 || oid == 3802) // json, jsonb
            {
                try
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    return js.DeserializeObject(raw);
                }
                catch
                {
                    return raw;
                }
            }
            return raw;
        }

        public List<Dictionary<string, object>> Query(string sql, params string[] parameters)
        {
            IntPtr connPtr = IntPtr.Zero;
            IntPtr connInfoPtr = AllocUtf8(_connString);
            IntPtr sqlPtr = AllocUtf8(sql);
            List<IntPtr> allocatedParams = new List<IntPtr>();
            IntPtr resPtr = IntPtr.Zero;

            try
            {
                connPtr = PQconnectdb(connInfoPtr);
                if (connPtr == IntPtr.Zero || PQstatus(connPtr) != CONNECTION_OK)
                {
                    string err = connPtr != IntPtr.Zero ? ReadUtf8(PQerrorMessage(connPtr)) : "No se pudo asignar conexion PostgreSQL";
                    throw new Exception("Error conectando a PostgreSQL: " + err.Trim());
                }

                int nParams = parameters != null ? parameters.Length : 0;
                IntPtr[] paramValues = nParams > 0 ? new IntPtr[nParams] : null;
                for (int i = 0; i < nParams; i++)
                {
                    IntPtr p = AllocUtf8(parameters[i]);
                    paramValues[i] = p;
                    if (p != IntPtr.Zero) allocatedParams.Add(p);
                }

                resPtr = PQexecParams(connPtr, sqlPtr, nParams, IntPtr.Zero, paramValues, IntPtr.Zero, IntPtr.Zero, 0);
                int status = PQresultStatus(resPtr);
                if (status != PGRES_TUPLES_OK && status != PGRES_COMMAND_OK)
                {
                    string rErr = ReadUtf8(PQresultErrorMessage(resPtr));
                    throw new Exception("Error SQL PostgreSQL: " + rErr.Trim());
                }

                List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
                if (status == PGRES_TUPLES_OK)
                {
                    int rowCount = PQntuples(resPtr);
                    int colCount = PQnfields(resPtr);
                    string[] colNames = new string[colCount];
                    uint[] colTypes = new uint[colCount];

                    for (int c = 0; c < colCount; c++)
                    {
                        colNames[c] = ReadUtf8(PQfname(resPtr, c));
                        colTypes[c] = PQftype(resPtr, c);
                    }

                    for (int r = 0; r < rowCount; r++)
                    {
                        Dictionary<string, object> row = new Dictionary<string, object>();
                        for (int c = 0; c < colCount; c++)
                        {
                            if (PQgetisnull(resPtr, r, c) == 1)
                            {
                                row[colNames[c]] = null;
                            }
                            else
                            {
                                string val = ReadUtf8(PQgetvalue(resPtr, r, c));
                                row[colNames[c]] = ConvertFieldValue(val, colTypes[c]);
                            }
                        }
                        rows.Add(row);
                    }
                }

                return rows;
            }
            finally
            {
                if (resPtr != IntPtr.Zero) PQclear(resPtr);
                if (connPtr != IntPtr.Zero) PQfinish(connPtr);
                if (connInfoPtr != IntPtr.Zero) Marshal.FreeHGlobal(connInfoPtr);
                if (sqlPtr != IntPtr.Zero) Marshal.FreeHGlobal(sqlPtr);
                foreach (IntPtr p in allocatedParams) Marshal.FreeHGlobal(p);
            }
        }

        public Dictionary<string, object> QuerySingle(string sql, params string[] parameters)
        {
            List<Dictionary<string, object>> rows = Query(sql, parameters);
            return rows.Count > 0 ? rows[0] : null;
        }
    }
}
