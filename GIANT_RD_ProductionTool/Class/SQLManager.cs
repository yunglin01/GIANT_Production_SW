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

class SQLManager
{
    private static string connstr_tmp = "Data Source={0}; Database={1};Trusted_Connection=false;TrustServerCertificate=True;User ID=step_user;Password=tektro@db@step";
    private string connstr = "";
    private SqlConnection conn;
    private string sDataSource = "";
		
	public SQLManager()
	{
        connstr = string.Format(connstr_tmp, Config.DB_IP_Server, Config.DB_Name);
    }

    public void SetConn(string sDB_IP, string sDB_Name)
    {
        connstr = string.Format(connstr_tmp, sDB_IP, sDB_Name);
    }

    public bool Connect()
	{
        try
        {
            conn = null;
            conn = new SqlConnection(connstr);

            sDataSource = conn.DataSource;

            Stopwatch sw = new Stopwatch();

            Thread t = new Thread(delegate ()
            {
                try
                {
                    sw.Start();
                    if (conn != null)
                        conn.Open();
                }
                catch (Exception e)
                {
                }
            });

            t.IsBackground = true;
            t.Start();

            while (3000 > sw.ElapsedMilliseconds && conn != null)
                if (t.Join(1))
                    break;

            sw.Stop();

            if (conn == null)
                return false;
            else if (conn.State == System.Data.ConnectionState.Open)
                return true;
            else
            {
                conn.Dispose();
                conn = null;
                return false;
            }
        }
        catch (Exception ex)
        {
            MsgManager.WriteLog("E", "[" + sDataSource + "] DBConnect", ex.Message.ToString());
            conn.Dispose();
            conn = null;
            return false;
        }
    }

    public void Close()
    {
		if (conn == null)
			return;

        conn.Close();
        conn.Dispose();
        conn = null;
    }

    public bool ExecuteSQL(List<string> sqlstr_list)
    {
        if (Connect() == false)
           return false;

        SqlTransaction transaction = conn.BeginTransaction();
        SqlCommand command = conn.CreateCommand();
		command.Connection = conn;
		command.Transaction = transaction;

        string sqlstr_tmp = "";

        try
        {
			foreach (string sqlstr in sqlstr_list)
			{
                sqlstr_tmp = sqlstr;
                Debug.WriteLine(sqlstr_tmp);
				command.CommandText = sqlstr;
				command.ExecuteNonQuery();
			}
			transaction.Commit();
            return true;
        }
		catch (Exception ex)
		{
            try
            {
                transaction.Rollback();
            }
            catch (Exception ex2)
            {
                MsgManager.WriteLog("E", "[" + sDataSource + "] ExecuteSQL", ex2.Message.ToString());
                throw ex2;
            }
            MsgManager.WriteLog("E", "[" + sDataSource + "] ExecuteSQL", ex.Message.ToString());
            MsgManager.WriteLog("E", "[" + sDataSource + "] ExecuteSQL", sqlstr_tmp);
            throw ex;
        }
		finally
		{
			Close();
		}
    }

    public bool ExecuteSQL(string sqlstr)
    {
		try
		{
			List<string> sqlstr_list = new List<string>();
			sqlstr_list.Add(sqlstr);
			return ExecuteSQL(sqlstr_list);
		}
		catch (Exception ex)
		{
			throw ex;
		}
    }

	public bool ExecuteSQL<T>(string sqlstr, List<T> rs_list)
	{
		if (Connect() == false)
			return false;

           
		try
		{
			conn.Execute("BEGIN TRANSACTION");
            conn.Execute(sqlstr, rs_list);
			conn.Execute("COMMIT");

            return true;
		}
		catch (Exception ex)
		{
			try
			{
				conn.Execute("ROLLBACK");
			}
			catch (Exception ex2)
			{
                MsgManager.WriteLog("E", "[" + sDataSource + "] ExecuteSQL", ex2.Message.ToString());
                throw ex2;
            }
            MsgManager.WriteLog("E", "[" + sDataSource + "] ExecuteSQL", ex.Message.ToString());
            throw ex;
        }
		finally
		{
			Close();
		}
	}

    public long GetDeviceIndex()
    {
        if (Connect() == false)
        {
            MsgManager.WriteLog("E", "[" + sDataSource + "] GetDeviceIndex", "資料庫Connect失敗!!");
            throw new Exception("資料庫Connect失敗!!");
        }

        SqlCommand command = conn.CreateCommand();
        command.Connection = conn;
        command.CommandType = CommandType.StoredProcedure;
        command.CommandText = "sp_get_runindex";
        //SqlParameter transStep_ID = command.Parameters.Add("@step_id", SqlDbType.NVarChar);
        //transStep_ID.Value = sStep_ID;
        //transStep_ID.Direction = ParameterDirection.Input;

        SqlParameter retRunIndex = command.Parameters.Add("@runindex", SqlDbType.BigInt);
        retRunIndex.Direction = ParameterDirection.Output;

        try
        {
            command.ExecuteNonQuery();
            long iRunIndex = (long)retRunIndex.Value;
            return iRunIndex;
        }
        catch (Exception ex)
        {
            MsgManager.WriteLog("E", "[" + sDataSource + "] GetDeviceIndex", ex.Message.ToString());
            throw ex;
        }
        finally
        {
            Close();
        }
    }

    public DataTable QuerySQL(string sqlstr)
	{
        DataTable dt = null;
        if (Connect() == false)
            return dt;

        try
        {
			SqlDataAdapter adapter = new SqlDataAdapter(sqlstr, conn);

            dt = new DataTable();
            adapter.Fill(dt);

        }
        catch (Exception ex)
        {
            MsgManager.WriteLog("E", "[" + sDataSource + "] QuerySQL", ex.Message.ToString());
            MsgManager.WriteLog("E", "[" + sDataSource + "] QuerySQL", sqlstr);
            throw ex;
        }
        finally
        {
            Close();
        }
        return dt;
    }

}
