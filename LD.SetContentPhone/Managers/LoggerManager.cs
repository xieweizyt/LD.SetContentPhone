using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LD.SetContentPhone.Managers
{
    public static class LoggerManager
    {
        private static readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
        private static readonly AutoResetEvent _logEvent = new AutoResetEvent(false);
        private static readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private static string _logFilePath;


        public static void Init()
        {
            string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            if (!Directory.Exists(logDir))
                Directory.CreateDirectory(logDir);

            _logFilePath = Path.Combine(logDir, $"{DateTime.Now:yyyy-MM-dd}.txt");

            // 启动后台写入线程
            Task.Factory.StartNew(WriteLogWorker, TaskCreationOptions.LongRunning);
        }

        /// <summary>
        /// 记录日志（线程安全）
        /// </summary>
        public static void WriteLog(string message)
        {
            string logLine = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} | {message}";
            _logQueue.Enqueue(logLine);
            _logEvent.Set(); // 通知写线程有新日志
        }

        /// <summary>
        /// 后台日志写入线程
        /// </summary>
        private static void WriteLogWorker()
        {
            try
            {
                using (var stream = new FileStream(_logFilePath, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (var writer = new StreamWriter(stream, Encoding.UTF8))
                {
                    while (!_cts.Token.IsCancellationRequested)
                    {
                        _logEvent.WaitOne(1000); // 等待信号或1秒超时

                        while (_logQueue.TryDequeue(out var line))
                        {
                            writer.WriteLine(line);
                        }

                        writer.Flush(); // 定期刷新，防止日志丢失
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"日志写入线程异常: {ex.Message}");
            }
        }

        /// <summary>
        /// 安全停止日志线程（程序退出时调用）
        /// </summary>
        public static void Stop()
        {
            _cts.Cancel();
            _logEvent.Set();
        }
    }
}
