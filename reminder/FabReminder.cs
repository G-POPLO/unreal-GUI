using Microsoft.Toolkit.Uwp.Notifications;
using System.Text.RegularExpressions;
using Windows.UI.Notifications;

namespace reminder
{
    internal class FabReminder
    {
        /// <summary>
        /// 读取领取时间并提醒，现在已废弃并由"Fab自动化领取资产"的功能替代
        /// </summary>
        public static async Task<DateTime?> GetLimitedTimeFreeEndDate()
        {
            try
            {
                // 使用Playwright直接查找具有指定class的h2元素
                // fabkit-Typography-root fabkit-Typography--align-start fabkit-Typography--intent-primary fabkit-Heading--xl ArhVH7Um
                string dateString = await Playwright.GetH2ElementTextAsync(
                    "https://www.fab.com/limited-time-free?lang=en",
                    "fabkit-Typography-root",
                    "fabkit-Typography--align-start",
                    "fabkit-Typography--intent-primary",
                    "fabkit-Heading--xl",
                    "ArhVH7Um");

                if (!string.IsNullOrEmpty(dateString))
                {
                    // 提取日期时间部分
                    // 注意：右括号在页面 HTML 中可能被截断或缺失，设为可选
                    var dateRegex = new Regex(@"Limited-Time Free \(Until ([A-Za-z0-9 :,AMPamp]+)\)?");
                    var dateMatch = dateRegex.Match(dateString);

                    if (dateMatch.Success)
                    {
                        string dateTimeString = dateMatch.Groups[1].Value;
                        // 解析日期时间字符串
                        // 格式示例: "Aug 26 at 9:59 AM ET" 或 "June 2 at 9:59 AM ET"
                        string[] parts = dateTimeString.Split(' ');
                        // 完整月份名称和缩写
                        string[] monthNames = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
                        string[] monthAbbrs = ["Jan", "Feb", "Mar", "Apr", "May", "June", "Jul", "Aug", "Sept", "Oct", "Nov", "Dec"];
                        string month = parts[0];
                        int monthIndex = Array.FindIndex(monthNames, m => m.Equals(month, StringComparison.OrdinalIgnoreCase)) + 1;
                        if (monthIndex < 1)
                        {
                            // 尝试匹配缩写
                            monthIndex = Array.FindIndex(monthAbbrs, m => m.Equals(month, StringComparison.OrdinalIgnoreCase)) + 1;
                        }

                        if (monthIndex < 1 || monthIndex > 12)
                            throw new ArgumentException($"无法识别的月份: {month}");

                        int day = int.Parse(parts[1]);
                        int hour = int.Parse(parts[3].Split(':')[0]);
                        int minute = int.Parse(parts[3].Split(':')[1]);
                        string amPm = parts[4];
                        int year = DateTime.Now.Year;
                        if (DateTime.Now.Month > monthIndex)
                        {
                            year++;
                        }

                        TimeZoneInfo easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
                        int hour24 = hour % 12 + (amPm.Equals("PM", StringComparison.CurrentCultureIgnoreCase) ? 12 : 0);
                        DateTime easternTime = new(year, monthIndex, day, hour24, minute, 0);
                        TimeZoneInfo chinaZone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
                        DateTime chinaTime = TimeZoneInfo.ConvertTime(easternTime, easternZone, chinaZone);

                        // 保存到配置文件
                        var configWriter = new IniConfig();
                        configWriter.WriteDateTime("LimitedTime", chinaTime);

                        return chinaTime;
                    }
                }
            }
            catch (Exception ex)
            {
                // 记录错误信息到控制台
                Console.WriteLine($"无法获取Fab免费资产截止日期: {ex.Message}");
                return null;
            }

            return null;
        }

        /// <summary>
        /// 自动化领取Fab免费资产
        /// </summary>
        /// <returns>领取结果，true表示成功</returns>
        //public static async Task<bool> AutoClaimFabAssetsAsync()
        //{
        //    try
        //    {
        //        Console.WriteLine("开始自动化领取Fab免费资产...");
        //        bool result = await Playwright.AutoClaimFabAssetsAsync();
        //        if (result)
        //        {
        //            Console.WriteLine("Fab免费资产自动化领取完成");
        //        }
        //        else
        //        {
        //            Console.WriteLine("Fab免费资产自动化领取失败");
        //        }
        //        return result;
        //    }
        //    catch (Exception ex)
        //    {
        //        Console.WriteLine($"自动化领取Fab免费资产时发生错误: {ex.Message}");
        //        return false;
        //    }
        //}

        /// <summary>
        /// 显示带操作按钮的通知，现在通知事件暂不使用
        /// </summary>
        /// <param name="title">通知标题</param>
        /// <param name="message">通知内容</param>
        /// <param name="button1Text">按钮1文本</param>
        /// <param name="button1Action">按钮1操作</param>
        /// <param name="button1Url">按钮1要打开的URL</param>
        /// <param name="button2Text">按钮2文本</param>
        /// <param name="button2Action">按钮2操作</param>
        public static void ShowNotificationWithUrls(string title, string message, string button1Text, string button1Action, string button1Url, string button2Text, string button2Action)
        {
            var toastContent = new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .AddButton(new ToastButton()
                    .SetContent(button1Text)
                    .AddArgument("action", button1Action)
                    .AddArgument("url", button1Url))
                .AddButton(new ToastButton()
                    .SetContent(button2Text)
                    .AddArgument("action", button2Action))
                .GetToastContent();

            var toast = new ToastNotification(toastContent.GetXml());
            ToastNotificationManagerCompat.CreateToastNotifier().Show(toast);
        }

        /// <summary>
        /// 发送Windows通知
        /// </summary>
        public static void SendFabNotification(DateTime limitedTime)
        {
            // 读取配置确定是否使用Epic启动器
            var configReader = new reminder.IniConfig();
            bool openEpic = configReader.ReadBool("OpenEpic", false);

            if (openEpic)
            {
                ShowNotificationWithUrls(
                    "Fab资产领取提醒",
                    $"新的Fab免费资产可领取，点击\"是\"打开Epic启动器",
                    "是",
                    "openUrl",
                    "com.epicgames.launcher://fab", // com.epicgames.launcher://fab/limited-time-free 无法使用，会显示错误页面
                    "否",
                    "dismiss");
            }
            else
            {
                ShowNotificationWithUrls(
                    "Fab资产领取提醒",
                    $"新的Fab免费资产可领取，点击\"是\"打开Fab网站",
                    "是",
                    "openUrl",
                    "https://www.fab.com/limited-time-free", // 使用浏览器链接
                    "否",
                    "dismiss");
            }
        }
    }
}
