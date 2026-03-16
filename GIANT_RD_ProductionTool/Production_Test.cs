using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Text;


namespace testwork
{
  
    public enum test_status
    {
        NULL,
        PASS,
        FAIL,
        ERROR,
        Testing,
        Programing
    }

    public abstract class Production_Test
    {
        public delegate void ShowUIResult_Event_Handler(test_status result);
        public abstract event ShowUIResult_Event_Handler onShow_UI_Result;

        public delegate void ShowInformationBox_Event_Handler(string Data);
        public abstract event ShowInformationBox_Event_Handler onShow_Information_Box;

        public delegate void ShowStatusBar_Event_Handler(string Data);
        public abstract event ShowStatusBar_Event_Handler onShow_StatusBar;

        public delegate void RunTestTimer_Event_Handler(bool bRunFlag);
        public abstract event RunTestTimer_Event_Handler onRunTestTimer;

        public string TestNumber = "";
        public string SerialNumber = "";
        public string GearBoxSerialNumber = "";
        public string OperatorNumber = "";

        public DateTime dtStartDate = new DateTime();
        public DateTime dtEndDate = new DateTime();

        public bool is_upper_btn_checked = false;
        public bool is_upper_btn_checked_1 = false;
        public bool is_upper_btn_checked_2 = false;
        public bool is_func_btn_checked = false;
        public bool is_lower_btn_checked = false;

        public abstract void Test_Process();
        public abstract void New_Default_Config();

        public virtual void ButtonTimer_timeout()
        {

        }

        public virtual string bool_to_result(bool test_result)
        {
            return test_result ? "PASS" : "FAIL";
        }

        public string GetParam_Value(string Param_Item)
        {
            string sParam_Value = "";
            DataRow[] dr = Config.dtRecipe.Select("Param_Item = '" + Param_Item + "'");
            if (dr.Length >= 0)
            {
                sParam_Value = dr[0]["Param_Value"].ToString();
            }

            return sParam_Value;
        }
    }

}
