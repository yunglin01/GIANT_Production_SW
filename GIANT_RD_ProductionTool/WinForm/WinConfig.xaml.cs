using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.IO;
using testwork;
using static testwork.Production_Test;

namespace Bosch_Production_Tool_Shifter_PCBA
{
    /// <summary>
    /// WinConfig.xaml 的互動邏輯
    /// </summary>
    public partial class WinConfig : Window
    {
        //記錄進入設定檔前使用那一個DB Name與Server的DB狀態
        string Tmp_DB_Name = "";
        DBConnState Tmp_ServerDBConnState = DBConnState.NoThing;

        public WinConfig()
        {
            InitializeComponent();
            Init();
        }

        void Init()
        {
            Tmp_DB_Name = Config.DB_Name;
            Tmp_ServerDBConnState = SQLControl.DBConnState_Server;

            if (Config.DB_Name == Config.PROD_DB)
                rdoDB_PROD.IsChecked = true;
            else
                rdoDB_TEST.IsChecked = true;

            txtStep_ID.Text = Config.Step_ID;
            txtLine_ID.Text = Config.Line_ID;
            txtTestProg_NO.Text = Config.TestProg_NO;
            txtBarcode_scanner_comport.Text = Config.Barcode_Scanner_Comport;
            txtFW_path.Text = Config.FW_Path;
            txtNET_path.Text = Config.NET_Path;

            gbDetail.Header = SQLControl.DBConnState_Server == DBConnState.Connected ? ("Server端" + Config.DB_Name + "資料庫設定") : "本機端設定";
            gbDetail.Foreground = SQLControl.DBConnState_Server == DBConnState.Connected ? new SolidColorBrush(Colors.Green) : new SolidColorBrush(Colors.Red);

            dtGrid.DataContext = Config.dtRecipe.DefaultView;
        //    dtGrid.AutoGenerateColumns = true;
            dtGrid.CanUserAddRows = false;

            txtTestProg_NO.IsEnabled = false;
            txtLine_ID.IsEnabled = false;
            txtStep_ID.IsEnabled = false;
        }

        private void btnOK_Click(object sender, RoutedEventArgs e)
        {
            if (rdoDB_PROD.IsChecked == true)
                Config.DB_Name = Config.PROD_DB;
            else
                Config.DB_Name = Config.TEST_DB;

            Config.Step_ID = txtStep_ID.Text;
            Config.Line_ID = txtLine_ID.Text;
            Config.TestProg_NO = txtTestProg_NO.Text;
            Config.Barcode_Scanner_Comport = txtBarcode_scanner_comport.Text;
            Config.FW_Path = txtFW_path.Text;
            Config.NET_Path = txtNET_path.Text;

            Config.Save_Config();
            DialogResult = true;
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (Config.DB_Name != Tmp_DB_Name) //因為是取消設定,故在此畫面的調整要作復原
            {
                Config.DB_Name = Tmp_DB_Name; //使用的DB作復原
            }

            //連線狀態NG=>OK, 測試條件要調整從DB取得, 要儲存
            //連線狀態OK=>NG, 測試條件不變
            if (SQLControl.DBConnState_Server != Tmp_ServerDBConnState)
            {
                if (SQLControl.DBConnState_Server == DBConnState.Connected)
                {
                    Config.Read_Config(true);
                }
            }

            DialogResult = false;
        }

        private void btnBrowser1_Click(object sender, RoutedEventArgs e)
        {
            FolderBrowserDialog path = new FolderBrowserDialog();
            path.ShowDialog();
            this.txtFW_path.Text = path.SelectedPath;
        }

        private void btnBrowser2_Click(object sender, RoutedEventArgs e)
        {
            FolderBrowserDialog path = new FolderBrowserDialog();
            path.ShowDialog();
            this.txtNET_path.Text = path.SelectedPath;
        }

        private void rdoDB_Checked(object sender, RoutedEventArgs e)
        {
            if (gbDetail is null)
                return;

            if (rdoDB_PROD.IsChecked == true)
                Config.DB_Name = Config.PROD_DB;
            else
                Config.DB_Name = Config.TEST_DB;

            SQLControl.ReConnect();
            gbDetail.Header = SQLControl.DBConnState_Server == DBConnState.Connected ? ("Server端" + Config.DB_Name + "資料庫設定") : "本機端設定";
            gbDetail.Foreground = SQLControl.DBConnState_Server == DBConnState.Connected ? new SolidColorBrush(Colors.Green) : new SolidColorBrush(Colors.Red);

            if (SQLControl.DBConnState_Server == DBConnState.Connected) //Server有連線時, 畫面才更新Config
                Config.Read_Config(false); //重讀設定檔,但不作儲存

            dtGrid.DataContext = Config.dtRecipe.DefaultView;
            dtGrid.CanUserAddRows = false;

        }
    }
}
