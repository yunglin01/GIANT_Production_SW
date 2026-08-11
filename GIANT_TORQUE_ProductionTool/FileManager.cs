using System;
using System.IO;
//using System.Diagnostics;

class FileManager
{
	public string[] File_Search(string path, string file_name, string title, string text)
	{
		string[] out_string = null;
		string line;
		string file_path = path + "\\" + file_name;
		try
		{
			if (!Directory.Exists(path))
			{
				Directory.CreateDirectory(path);
			}

			if (!File.Exists(file_path))
			{
				// Create a file to write to.
				using StreamWriter sw = File.CreateText(file_path);
				sw.WriteLine(title);
				sw.Close();
			}

			System.IO.StreamReader file = new System.IO.StreamReader(file_path);
			while ((line = file.ReadLine()) != null)
			{
				if (line.Contains(text))
				{
					string[] buff = line.Split(',');
					Array.Resize(ref out_string, buff.Length);
					Array.Copy(buff, out_string, buff.Length);
					break;
				}
			}
			file.Close();
		}
		catch
		{
			out_string = null;
		}
		return out_string;
	}
	public void File_Add_Log(string path, string file_name, string title, string text)
	{
		try
		{
			if (!Directory.Exists(path))
			{
				Directory.CreateDirectory(path);
			}

			string file_path = path + "\\" + file_name;

			if (!File.Exists(file_path))
			{
				// Create a file to write to.
				using StreamWriter sw = File.CreateText(file_path);
				sw.WriteLine(title);
				sw.Close();
			}
			System.IO.File.AppendAllText(file_path, text + Environment.NewLine);
		}
		catch
		{

		}
	}
	public bool File_Log_Replace(string path, string file_name, string oldText, string newText)
	{
		string file_path = path + "\\" + file_name;
		try
		{
			System.IO.StreamReader file_old = new System.IO.StreamReader(file_path);

			string context = file_old.ReadToEnd();
			file_old.Close();
			//Console.WriteLine(context);
			context = context.Replace(oldText, newText);
			//Console.WriteLine(context);


			System.IO.StreamWriter file_new = new System.IO.StreamWriter(file_path, false);
			file_new.Write(context);

			file_new.Close();
			return true;
		}
		catch
		{
			return false;
		}



		/*
        try
        {
            string file_path = path + "\\" + file_name;

            if (File.Exists(file_path))
            {
                var Fi = from line in File.ReadLines(file_path)
                         where line.Contains(text)
                         select new
                         {
                             Line = line
                         };
                return true;
            }
            else
            {
                return false;
            }

                
        }
        catch
        {
            return false;
        }
        */
	}

	public bool File_Exists(string path, string file_name)
	{
		string file_path = path + "\\" + file_name;
		if (Directory.Exists(path))
		{
			if (File.Exists(file_path))
			{
				return true;
			}
		}
		return false;
	}

	public string File_Read(string path, string file_name)
	{
		string file_path = path + "\\" + file_name;
		try
		{
			return File.ReadAllText(file_path);
		}
		catch
		{
			return "";
		}
	}

	public bool File_CreateText(string path, string file_name, string text)
	{
		string file_path = path + "\\" + file_name;
		try
		{
			if (Directory.Exists(path))
			{
                using StreamWriter sw = File.CreateText(file_path);
                sw.WriteLine(text);
                sw.Close();
				return true;
			}
		}
		catch
		{

		}
		return false;
	}

	public bool File_Delete(string path, string file_name)
	{
		string file_path = path + "\\" + file_name;
		try
		{
			if (Directory.Exists(path))
			{
				if (File.Exists(file_path))
				{
					File.Delete(file_path);
					return true;
				}
			}
		}
		catch
		{

		}
		return false;
	}

	public bool File_Clear(string path, string file_name)
	{
		if (File_Exists(path, file_name))
		{
			if (File_Delete(path, file_name))
			{
				return true;
			}
		}
		return false;
	}
}