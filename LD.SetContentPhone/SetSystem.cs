using LD.SetContentPhone.Managers;
using LD.SetContentPhone.Models;
using Sunny.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LD.SetContentPhone
{
    public partial class SetSystem : UIPage
    {
        public SetSystem()
        {
            InitializeComponent();

            Init();
        }

        private void Init()
        {
            var data = JsonHelper.Read<ConfigModel>() ?? new ConfigModel();

            txt_SendContent.Text = data.SendContent;
            txt_SendPhone.Text = data.SendPhone;

            SmsConfig.ConfigModel = data;
            SmsConfig.SendPhones = data.SendPhone.Split("\r\n").ToList();
        }

        private void btn_Save_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(txt_SendContent.Text))
            {
                this.ShowWarningDialog2("发送内容为空");
                return;
            }

            if (string.IsNullOrEmpty(txt_SendContent.Text))
            {
                this.ShowWarningDialog2("发送号码为空");
                return;
            }

            ConfigModel data = new ConfigModel();
            data.SendContent = txt_SendContent.Text;
            data.SendPhone = txt_SendPhone.Text;

            SmsConfig.ConfigModel = data;
            SmsConfig.SendPhones = data.SendPhone.Split("\r\n").ToList();
            JsonHelper.Write(data);
        }
    }
}
