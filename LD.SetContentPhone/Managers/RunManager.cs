using LD.SetContentPhone.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LD.SetContentPhone.Managers
{
    public class RunManager
    {
        public event Action<string> ShowMsg;

        private Dictionary<string, AbstractSendManager> _dic;

        // 中心号码对象
        private ConcurrentQueue<string> _dataQueue = new ConcurrentQueue<string>();
        private bool _isMock;
        public RunManager(bool isMock)
        {
            _isMock = isMock;
        }

        // 控制
        private CancellationTokenSource _cts;
        private ManualResetEventSlim _pauseEvent = new ManualResetEventSlim(true);
        // 状态
        public bool IsRunning { get; private set; } = false;
        // true = 单线程轮询；false = 每个manager一个线程
        public bool IsSingleSendMode { get; set; } = false;
        public int ConsumedCount => _consumedCount;
        private int _consumedCount = 0;

        /// <summary>
        /// 设置执行对象
        /// </summary>
        /// <param name="dic"></param>
        public void SetDicCom(Dictionary<string, AbstractSendManager> dic)
        {
            _dic = dic;
        }

        /// <summary>
        /// 持续添加队列数据
        /// </summary>
        /// <param name="lists"></param>
        public void AddDataQueue(List<string> lists)
        {
            foreach (var item in lists)
                _dataQueue.Enqueue(item);
        }

        /// <summary>
        /// 获取未执行的号码
        /// </summary>
        /// <returns></returns>
        public List<string> GetNotExecPhones()
        {
            if (!_cts.Token.IsCancellationRequested)
            {
                ShowMsg.Invoke("没有停止发送。");
                return new List<string>();
            }

            var list = _dataQueue.ToList();
            _dataQueue.Clear();
            return list;
        }

        /// <summary>
        /// 启动
        /// </summary>
        public void Start()
        {
            if (IsRunning) return;

            if (_dataQueue.IsEmpty)
            {
                ShowMsg.Invoke("没有可消费的数据。");
                return;
            }

            if (_dic.Count == 0)
            {
                ShowMsg.Invoke("没有配置任何 SerialPortManager。");
                return;
            }

            _cts = new CancellationTokenSource();
            _pauseEvent.Set();
            IsRunning = true;

            StartLoopMode();
        }

        /// <summary>
        /// 暂停
        /// </summary>
        public void Pause() => _pauseEvent.Reset();

        /// <summary>
        /// 继续
        /// </summary>
        public void Resume() => _pauseEvent.Set();

        /// <summary>
        /// 停止
        /// </summary>
        public void Stop()
        {
            _cts?.Cancel();
            IsRunning = false;
            _pauseEvent.Set();
        }

        public void TryOpen(string key)
        {
            if (_dic.TryGetValue(key, out var manager))
            {
                lock (manager.LockObj)
                {
                    manager.TryOpen();
                }
            }
        }

        public void CloseCom(string key)
        {
            if (_dic.TryGetValue(key, out var manager))
            {
                manager.Close();
            }
        }

        /// <summary>
        /// 模式1：单线程循环消费（轮询各个 SerialPortManager）
        /// </summary>
        private async Task StartLoopMode()
        {
            await Task.Run(async () =>
             {
                 try
                 {
                     var keys = _dic.Keys.ToList();
                     int managerIndex = 0;

                     while (!_cts.Token.IsCancellationRequested)
                     {
                         // 获取发送对象
                         string key = keys[managerIndex % keys.Count];
                         AbstractSendManager manager = _dic[key];
                         managerIndex++;

                         // 中心号码队列空 或者 当前对象不可发送
                         if (_dataQueue.IsEmpty || manager.SendStatus == EnumSendStatus.Error)
                         {
                             Thread.Sleep(100);
                             continue;
                         }

                         _pauseEvent.Wait(_cts.Token);

                         // 获取中心号码
                         string centerPhone = GetCenterPhone();
                         var result = await manager.SetCSCA(centerPhone);

                         if (result == "OK")
                         {
                             ManagerSendMsg(manager);
                         }
                         else
                         {
                             manager.SendStatus = EnumSendStatus.Error;
                             _dataQueue.Enqueue(centerPhone);
                         }
                     }
                 }
                 catch (OperationCanceledException) { }
                 finally { IsRunning = false; }
             }, _cts.Token);
        }

        private void ManagerSendMsg(AbstractSendManager manager)
        {
            lock (manager.LockObj)
            {
                manager.RunStatus = EnumRunStatus.SendMsg;

                // 发送状态错误不发送
                if (manager.SendStatus == Models.EnumSendStatus.Error)
                {
                    return;
                }

                string phone = GetSendPhone();
                if (!string.IsNullOrEmpty(phone))
                {
                    string content = BuildSendContent(SmsConfig.ConfigModel.SendContent);
                    manager.SendSmsByPhone(phone, content);

                    // 累积发送数量 原子性
                    Interlocked.Increment(ref _consumedCount);
                }
            }
        }

        private string BuildSendContent(string content)
        {
            return $"{content}";
        }

        private string GetCenterPhone()
        {
            _dataQueue.TryDequeue(out string data);
            return data;
        }
        private string GetSendPhone()
        {
            if (SmsConfig.SendPhones.Count == 1)
            {
                return SmsConfig.SendPhones[0];
            }

            Random random = new Random();
            int index = random.Next(SmsConfig.SendPhones.Count);
            return SmsConfig.SendPhones[index];
        }
    }
}
