using System;
using System.IO;

internal static class CrashLogger
{
    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "crash_log.txt");
    private static readonly object LockObj = new object();

    public static void Log(string context, Exception ex)
    {
        lock (LockObj)
        {
            try
            {
                File.AppendAllText(LogPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\r\n\r\n");
            }
            catch
            {
                // 寫 log 本身失敗不該再讓程式多一次崩潰
            }
        }
    }
}
