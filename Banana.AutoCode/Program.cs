using Banana.AutoCode.Core;
using Banana.AutoCode.DbSchema;
#if NET
using MySqlConnector;
#else
using MySql.Data.MySqlClient;
#endif
using Oracle.ManagedDataAccess.Client;
using Npgsql;
using System;
using System.Data.Common;
using System.Data.SqlClient;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Windows.Forms;

namespace Banana.AutoCode
{
    static class Program
    {
        static Program()
        {
#if NET
            DbProviderFactories.RegisterFactory("System.Data.SQLite", SQLiteFactory.Instance);
            //DbProviderFactories.RegisterFactory("MySql.Data.MySqlClient", MySqlClientFactory.Instance);
            DbProviderFactories.RegisterFactory("MySqlConnector", MySqlConnectorFactory.Instance);
            DbProviderFactories.RegisterFactory("Oracle.ManagedDataAccess.Client", OracleClientFactory.Instance);
            DbProviderFactories.RegisterFactory("System.Data.SqlClient", SqlClientFactory.Instance);
            DbProviderFactories.RegisterFactory("Microsoft.Data.SqlClient", Microsoft.Data.SqlClient.SqlClientFactory.Instance);
            DbProviderFactories.RegisterFactory("Npgsql", NpgsqlFactory.Instance);
            // 达梦：net8 不读取 app.config 的 system.data/DbProviderFactories，必须在此注册，
            // 否则测试连接时 DbProviderFactories.GetFactory("DM.DmProvider") 抛 ArgumentException。
            DbProviderFactories.RegisterFactory(DbProviderConfig.NS.DM_DmProvider, Dm.DmClientFactory.Instance);
#endif
        }

        [STAThread]
        static void Main()
        {
            SetEnvironment();
            CultureHelper.SetCulture();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Main());
        }

        static void SetEnvironment()
        {
            string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(path))
            {
                path = AppDomain.CurrentDomain.BaseDirectory;
            }
            var directory = System.IO.Path.GetDirectoryName(path);
            Environment.CurrentDirectory = directory;
            Environment.SetEnvironmentVariable("APP_DIR", directory);
            Environment.SetEnvironmentVariable("OUTPUT_DIR", Path.Combine(directory, ConfigConstants.OUTPUT_DIR));
            Environment.SetEnvironmentVariable("TEMPLATES_DIR", Path.Combine(directory, ConfigConstants.TEMPLATES_DIR));
            OracleConfiguration.BindByName = true;
        }
    }
}
