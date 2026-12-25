using Banana.AutoCode.DbSchema;
using Banana.AutoCode.Resources;
#if NET
using MySqlConnector;
#else
using MySql.Data.MySqlClient;
#endif
using Oracle.ManagedDataAccess.Client;
using System;
using System.Configuration;
using System.Data;
using System.Data.Common;
using System.Data.SqlClient;
using System.Data.SQLite;
using System.Diagnostics;
using System.Resources;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Banana.AutoCode.Forms
{
    public partial class DbConnBuilderPanel : Form
    {
        protected ResourceManager ResourceMgr = new ResourceManager(typeof(DbConnBuilderPanel));
        private DbPanel _dbPanel;

        // 编辑已有连接时保留原始模型：SQL Server 的库名（Initial Catalog）不在对话框里编辑，
        // 保存时从原模型带过来，避免被「实例」输入框改写。
        private DbViewModel _originalModel;

        public DbConnBuilderPanel()
        {
            InitializeComponent();
        }

        public DbConnBuilderPanel(DbPanel dbPanel) : this()
        {
            _dbPanel = dbPanel;
            InitUIValues();
        }

        public DbConnBuilderPanel(DbPanel dbPanel, ConnectionStringSettings connSetting) : this()
        {
            _dbPanel = dbPanel;

            InitUIValues();
            var model = DbProviderConfig.CreateDbViewModel(connSetting);
            InitModel(model);
        }

        private void InitUIValues()
        {
            cboDataProvider.Items.Clear();
            var dataProviders = DbProviderConfig.GetDataProviders();
            foreach (var item in dataProviders)
            {
                cboDataProvider.Items.Add(item);
            }

            // 可编辑 ComboBox 的编辑区不触发 DrawItem，改为 DropDownList 后
            // 收起状态的图标与列表项由同一套 DrawItem 绘制。
            cboDataProvider.DropDownStyle = ComboBoxStyle.DropDownList;
            DbIconComboBox.Apply(cboDataProvider);
            cboDataProvider.DrawItem += new DrawItemEventHandler(cboDataProvider_DrawItem);
            DbIconComboBox.FitDropDownWidth(cboDataProvider);
        }

        private void cboDataProvider_DrawItem(object sender, DrawItemEventArgs e)
        {
            var combo = sender as ComboBox;
            if (combo == null)
            {
                return;
            }

            // provider 是下拉项的内部键值（常量，如 "DM"），
            // 用作图标映射和 SelectedItem 判定；display 是绘制时给用户看的显示名。
            var provider = e.Index >= 0 && e.Index < combo.Items.Count
                ? combo.GetItemText(combo.Items[e.Index])
                : combo.Text;
            var display = DbProviderConfig.GetDisplay(provider);

            // 设计器里不取图标，降级为纯文本绘制，避免设计时异常。
            if (this.DesignMode || combo.Items.Count == 0)
            {
                DbIconComboBox.DrawPlain(e, combo, display);
                return;
            }

            DbIconComboBox.Draw(e, combo, display, provider);
        }

        private void InitModel(DbViewModel model)
        {
            if (model == null)
            {
                return;
            }

            cboDataProvider.Text = model.Provider;
            txtServer.Text = model.Server;
            txtName.Text = model.Name;
            // SQL Server 下「实例」表示具名实例；其余 Provider 仍沿用原语义（库名/服务名/文件路径）。
            txtInstance.Text = model.Provider == DbProviderConfig.SqlServer ? model.ServerInstance : model.Instance;
            _originalModel = model;
            txtUser.Text = model.User;
            if (model.Port > 0)
            {
                txtPort.Text = model.Port.ToString();
            }
            txtPassword.Text = model.Password;
        }

        private ConnectionStringSettings BuildSettings()
        {
            var model = GetModel();

            return DbProviderConfig.ToSettings(model) ?? new ConnectionStringSettings() { Name = model?.Name }; 
        }

        private DbViewModel GetModel()
        {
            var model = new DbViewModel();
            model.Provider = cboDataProvider.Text;
            model.Server = txtServer.Text;
            model.User = txtUser.Text;
            model.Password = txtPassword.Text;
            var port = 0;
            int.TryParse(txtPort.Text, out port);
            model.Port = port;
            model.Name = txtName.Text;

            if (model.Provider == DbProviderConfig.SqlServer)
            {
                model.ServerInstance = txtInstance.Text;
                model.Instance = _originalModel == null ? String.Empty : _originalModel.Instance;
            }
            else
            {
                model.Instance = txtInstance.Text;
            }

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                var suffix = String.IsNullOrWhiteSpace(model.Instance) ? model.ServerInstance : model.Instance;
                model.Name = model.Provider + ":" + suffix;
            }

            return model;
        }

        private void RefreshConnStrings()
        {
            if (_dbPanel == null)
            {
                return;
            }

            _dbPanel.InitConnStrings();
        }

        protected void AddOrUpdateConnectionStrings(ConnectionStringSettings settings)
        {
            var title = ResourceMgr.GetString("TestConnTitle") ?? "Test Result";
            var success = false;
            var msg = string.Empty;
            try
            {
                var configFile = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
                var collection = configFile.ConnectionStrings.ConnectionStrings;
                if (collection[settings.Name] == null)
                {
                    collection.Add(settings);
                }
                else
                {
                    collection[settings.Name].ConnectionString = settings.ConnectionString;
                    collection[settings.Name].ProviderName = settings.ProviderName;
                }
                configFile.Save(ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection(configFile.ConnectionStrings.SectionInformation.Name);
                success = true;
                RefreshConnStrings();
                msg = String.Format(Localization.Save_ConnectionString_Success, settings.Name);
                Trace.WriteLine(msg);
            }
            catch (ConfigurationErrorsException ex)
            {
                success = false;
                msg = Localization.Save_ConnectionString_Exception + ex.Message;
                Trace.WriteLine(Localization.Save_ConnectionString_Exception + ex);
            }

            var icon = success ? MessageBoxIcon.Information : MessageBoxIcon.Warning;
            MessageBox.Show(msg, title, MessageBoxButtons.OK, icon);
        }

        private void btnTest_Click(object sender, EventArgs e)
        {
            var settings = BuildSettings();
            if (settings == null)
            {
                return;
            }
            var success = false;
            try
            {
                var factory = DbProviderFactories.GetFactory(settings.ProviderName);
                using (var conn = factory.CreateConnection())
                {
                    conn.ConnectionString = settings.ConnectionString;
                    // Trace.WriteLine(conn.ConnectionString);
                    conn.Open();
                    success = conn.State == ConnectionState.Open;
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine(ex);
            }
            var title = ResourceMgr.GetString("TestConnTitle") ?? "Test Result";
            var msg = success ? Localization.Test_Connection_Success : Localization.Test_Connection_Fail;
            var icon = success ? MessageBoxIcon.Information : MessageBoxIcon.Warning;
            MessageBox.Show(msg, title, MessageBoxButtons.OK, icon);
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            var settings = BuildSettings();
            if (settings == null)
            {
                return;
            }

            AddOrUpdateConnectionStrings(settings);
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void cboDataProvider_SelectedIndexChanged(object sender, EventArgs e)
        {
            var provider = cboDataProvider.Text;
            var port = DbProviderConfig.ToPort(provider);
            txtPort.Text = port == 0 ? string.Empty : port.ToString();
        }
    }
}
