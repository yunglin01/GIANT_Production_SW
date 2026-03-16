using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Shapes;

public static class MsgManager
{
    public delegate void ShowUIWindow_Event_Handler(string message);
    public static event ShowUIWindow_Event_Handler onShowUIWindow;

    public static void MsgBoxWrite(string MsgContext)
    {
        MsgBoxWrite("I", "訊息", MsgContext);
    }

    public static void MsgBoxWrite(string Type, string Title, string MsgContext)
    {
        MessageBox.Show(Type + ":" + MsgContext, Title);
        WriteLog(Type, Title, MsgContext);
    }

    public static void Show(string MsgContext)
    {
        Show("I", "訊息", MsgContext);
    }
    public static void Show(string Type, string Title, string MsgContext)
    {
        //MessageBox.Show(Type + ":" + MsgContext, Title);
        ShowUIWindow(Type, Title, MsgContext);
        WriteLog(Type, Title, MsgContext);
    }

    public static void WriteLog(string MsgContext)
    {
        WriteLog("I", "訊息", MsgContext);
    }

    public static void WriteLog(string Type, string Title, string MsgContext)
    {
        string sNowDate = DateTime.Now.ToString("yyyyMMdd");
        string sFileName = sNowDate + ".txt";
        string sPath = Directory.GetCurrentDirectory() + "\\Log";

        if (!Directory.Exists(sPath))
        {
            Directory.CreateDirectory(sPath);
        }

        string sFilePath = sPath + "\\" + sFileName;
        //開始寫檔
        using (StreamWriter sw = new StreamWriter(sFilePath, true))
        {
            string sMsg = DateTime.Now.ToString("HH:mm:ss") + " (" + Type + ") " + Title + " : " + MsgContext.Replace("\r\n", " ");
            sw.WriteLine(sMsg);
            sw.Close();
        }

    }

    private static void ShowUIWindow(string Type, string Title, string MsgContext)
    {
        string sMsg = DateTime.Now.ToString("HH:mm:ss") + " (" + Type + ") " + Title + " : " + MsgContext.Replace("\r\n", " ");
        onShowUIWindow?.Invoke(sMsg);
    }

    public static void DeleteLog(int KeepDays)
    {
        string sPath = Directory.GetCurrentDirectory() + "\\Log";
        string[] fileList = Directory.GetFiles(sPath, "*.txt");

        foreach (string f in fileList)
        {
            DateTime dt = File.GetLastWriteTime(f);

            System.TimeSpan diff = DateTime.Now.Subtract(dt);
            if (diff.Days > KeepDays) //要超過KeepDays天數才作刪除Log檔案
                File.Delete(f);
        }
    }
}
