using System;
using System.Data;
using System.Collections.Generic;
using System.Text;
using Microsoft.Data.SqlClient;
using Dapper;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Markup;
using System.Windows;
using System.Data.Common;
using System.Threading;
using testwork;

class SQLControl
{
    public static SQLManager oDB_Server = new SQLManager();
    public static SQLManager oDB_Local = new SQLManager();

    public static DBConnState DBConnState_Server = DBConnState.NoThing;
    public static DBConnState DBConnState_Local = DBConnState.NoThing;

    public SQLControl()
    {

    }

    public static void ReConnect() //重新連線,取得現況連線狀態
    {
        oDB_Server.SetConn(Config.DB_IP_Server, Config.DB_Name);
        oDB_Local.SetConn("127.0.0.1", Config.DB_Name);

        if (oDB_Local.Connect())
            DBConnState_Local = DBConnState.Connected;
        else
            DBConnState_Local = DBConnState.Disconnected;
        oDB_Local.Close();

        if (oDB_Server.Connect())
            DBConnState_Server = DBConnState.Connected;
        else
            DBConnState_Server = DBConnState.Disconnected;
        oDB_Server.Close();
    }

    public static bool ExecuteSQL(List<string> sqlstr_list) //處理順序為Server => Local
    {
        bool bExecuteSuccess_Server = false;
        bool bExecuteSuccess_Local = false;

        //需作sqlstr_list調整
        List<string> sqlstr_list_server = new List<string>();
        List<string> sqlstr_list_client = new List<string>();

        long iRunIndex_server = 0;
        long iRunIndex_local = 0;

        try
        {
            // Server端處理
            try
            {
                iRunIndex_server = oDB_Server.GetDeviceIndex();

                string str_tmp = "";
                foreach (string sqlstr in sqlstr_list)
                {
                    str_tmp = string.Format(sqlstr, iRunIndex_server, ", INSERT_DBDATE, INSERT_DBUSER", ", GETDATE(),'step_user'");
                    sqlstr_list_server.Add(str_tmp);
                }

                
                if (DBConnState_Server == DBConnState.Connected)
                {
                    oDB_Server.ExecuteSQL(sqlstr_list_server);
                    bExecuteSuccess_Server = true;
                }
            }
            catch (Exception ex)
            {

            }

            // 產線本機端處理
            try
            {
                iRunIndex_local = oDB_Local.GetDeviceIndex();

                string str_tmp = "";
                foreach (string sqlstr in sqlstr_list)
                {
                    if (bExecuteSuccess_Server)
                    {
                        str_tmp = string.Format(sqlstr, iRunIndex_local, ", INSERT_DBDATE, INSERT_DBUSER, RUNINDEX_MAP", (", GETDATE(), 'step_user', " + iRunIndex_server));
                        sqlstr_list_client.Add(str_tmp);
                    }
                    else
                    {
                        str_tmp = string.Format(sqlstr, iRunIndex_local, ", INSERT_DBDATE, INSERT_DBUSER", ", GETDATE(), 'step_user'");
                        sqlstr_list_client.Add(str_tmp);
                    }
                }

                if (DBConnState_Local == DBConnState.Connected)
                {
                    oDB_Local.ExecuteSQL(sqlstr_list_client);
                    bExecuteSuccess_Local = true;
                }

                if (bExecuteSuccess_Server && bExecuteSuccess_Local)
                {
                    string sqlstr = "";
                    sqlstr += "update DEVICE_RUN set RUNINDEX_MAP = " + iRunIndex_local.ToString() + " where RUNINDEX = " + iRunIndex_server.ToString();
                    oDB_Server.ExecuteSQL(sqlstr);
                }
            }
            catch (Exception ex)
            {

            }

            if (bExecuteSuccess_Server == false && bExecuteSuccess_Local == false)
            {
                throw new Exception("測試結果寫入SQL " + Config.DB_Name + " DB Error，請確認");
            }

            return true;
        }
        catch (Exception ex)
        {
            throw ex;
        }

    }

    public static DataTable QuerySQL(string sqlstr) //處理順序為Server => Local
    {
        Debug.WriteLine("QuerySQL:" + sqlstr);
		DataTable dt = new DataTable();
        DataTable dt1 = new DataTable();
        DataTable dt2 = new DataTable();

        try
        {
            if (DBConnState_Server == DBConnState.Connected)
            {
                dt1 = oDB_Server.QuerySQL(sqlstr);
                dt.Merge(dt1);
            }
        }
        catch (Exception ex)
        {

        }

        try
        {
            if (DBConnState_Local == DBConnState.Connected)
            {
                dt2 = oDB_Local.QuerySQL(sqlstr);
                dt.Merge(dt2);
            }

        }
        catch (Exception ex)
        {

        }

        return dt;
    }
    public static string GetNextSequence(string prodID)
    {
        string nextSeq = "";
        bool bExecuteSuccess_Server = false;
        try
        {
            try
            {
                if (DBConnState_Server == DBConnState.Connected)
                {
                    string sqlstr = "";
                    sqlstr += " DECLARE @Seq CHAR(6);";
                    sqlstr += " EXEC dbo.usp_GetNextSequence";
                    sqlstr += "     @ProdID = '" + prodID + "',";
                    sqlstr += "     @NextSeq = @Seq OUTPUT;";
                    sqlstr += " SELECT @Seq AS NextSeq;";

                    Debug.WriteLine("GetNextSequence sqlstr: " + sqlstr);

                    DataTable dt = oDB_Server.QuerySQL(sqlstr);
                    if (dt != null && dt.Rows.Count > 0)
                    {
                        nextSeq = dt.Rows[0]["NextSeq"].ToString();
                        bExecuteSuccess_Server = true;
                    }
                    else
                    {
                        Debug.WriteLine("GetNextSequence: dt null or empty");
                    }
                }
                else
                {
                    Debug.WriteLine("GetNextSequence: DBConnState_Server = " + DBConnState_Server);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GetNextSequence inner ex: " + ex.Message);
            }
            if (!bExecuteSuccess_Server)
                throw new Exception("取號失敗，請確認 " + Config.DB_Name + " DB 連線");
            return nextSeq;
        }
        catch (Exception ex)
        {
            throw ex;
        }
    }
}
