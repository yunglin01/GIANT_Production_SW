using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using testwork;
using static testwork.Production_Test;

namespace Bosch_Production_Tool_Shifter_PCBA
{
    /// <summary>
    /// WinProgress.xaml 的互動邏輯
    /// </summary>
    public partial class WinProgress : Window
    {
        private static System.Threading.Timer Timer1;
        private static int iTimes = -1;

        public WinProgress()
        {
            InitializeComponent();

            Timer1 = new System.Threading.Timer(this.Timer_Ticked, null, 0, 100);
        }


        private void Timer_Ticked(Object stateInfo)
        {
            Action methodDelegate = delegate ()
            {
                iTimes--;
                if(iTimes <= 0)
                {
                    iTimes = 11;
                    this.lblStatus.Content = "Wait";
                }

                if (SQLControl.DBConnState_Server == DBConnState.NoThing)
                {
                    this.lblStatus.Content += ".";
                }
                else
                {
                    this.Close();
                }
            };
            this.Dispatcher.BeginInvoke(methodDelegate);
        }
    }
}
