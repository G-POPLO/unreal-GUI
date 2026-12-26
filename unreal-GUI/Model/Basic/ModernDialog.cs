using iNKORE.UI.WPF.Modern.Controls;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using unreal_GUI.Model.DialogContent;

namespace unreal_GUI.Model.Basic
{
    /// <summary>
    /// 添加模板类别对话框返回的数据
    /// </summary>
    public sealed record CategoriesDialogResult(string CategoriesText, string IconPath, string CategoryKey);

    public static class ModernDialog
    {
        private const double MessageMaxWidth = 400;
        private const double MarkdownMaxWidth = 520;
        private const double MarkdownMaxHeight = 400;
        private const string InfoGlyph = "\uF167";
        private const string ErrorGlyph = "\uEA39";

        // ContentDialog 同一时间只能打开一个，用信号量串行化所有弹窗
        private static readonly SemaphoreSlim DialogLock = new(1, 1);

        /// <summary>
        /// 串行显示对话框，避免多个 ContentDialog 同时打开导致异常
        /// </summary>
        private static async Task<ContentDialogResult> ShowInternalAsync(ContentDialog dialog)
        {
            await DialogLock.WaitAsync();
            try
            {
                return await dialog.ShowAsync();
            }
            finally
            {
                DialogLock.Release();
            }
        }

        /// <summary>
        /// 显示一个带 Yes/No 按钮的对话框
        /// </summary>
        /// <param name="defaultButton">回车触发的默认按钮，破坏性操作应传 Close</param>
        public static async Task<bool> ShowConfirmAsync(
            string message,
            string title = "提示",
            ContentDialogButton defaultButton = ContentDialogButton.Primary)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = CreateWrappedText(message),
                PrimaryButtonText = "是",
                CloseButtonText = "否",
                DefaultButton = defaultButton
            };

            var result = await ShowInternalAsync(dialog);
            return result == ContentDialogResult.Primary;
        }

        /// <summary>
        /// 显示一个带 Yes/No 按钮的对话框，但消息内容支持 Markdown 格式
        /// </summary>
        public static async Task<bool> ShowMarkdownAsync(string message, string title = "提示")
        {
            var markdownViewer = new Markdig.Wpf.MarkdownViewer
            {
                Markdown = message
            };
            markdownViewer.Document.FontFamily = new FontFamily("Microsoft YaHei UI");
            // 跟随应用主题前景色，避免深色主题下 Markdown 文本不可读
            if (Application.Current?.TryFindResource("TextFillColorPrimaryBrush") is Brush foreground)
            {
                markdownViewer.Document.Foreground = foreground;
            }

            // 限制尺寸并启用滚动，避免长更新日志撑出屏幕
            var scrollViewer = new ScrollViewer
            {
                Content = markdownViewer,
                MaxWidth = MarkdownMaxWidth,
                MaxHeight = MarkdownMaxHeight,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            var dialog = new ContentDialog
            {
                Title = title,
                Content = scrollViewer,
                PrimaryButtonText = "是",
                CloseButtonText = "否",
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await ShowInternalAsync(dialog);
            return result == ContentDialogResult.Primary;
        }

        /// <summary>
        /// 显示一个仅 OK 按钮的对话框，用于信息提示
        /// </summary>
        public static async Task ShowInfoAsync(string message, string title = "提示")
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = CreateMessageContent(InfoGlyph, message),
                CloseButtonText = "确定"
            };

            await ShowInternalAsync(dialog);
        }

        /// <summary>
        /// 显示一个带错误信息的对话框，包含"复制信息到剪切板"和"确认"按钮
        /// </summary>
        public static async Task ShowErrorAsync(string message, string title = "错误")
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = CreateMessageContent(ErrorGlyph, message),
                PrimaryButtonText = "复制信息到剪切板",
                DefaultButton = ContentDialogButton.Close,
                CloseButtonText = "确认"
            };

            var result = await ShowInternalAsync(dialog);
            if (result == ContentDialogResult.Primary)
            {
                try
                {
                    Clipboard.SetDataObject(message ?? string.Empty, true);
                }
                catch (Exception)
                {
                    // 剪贴板被其他程序占用时忽略复制失败，避免中断提示流程
                }
            }
        }

        /// <summary>
        /// 显示可自定义按钮的对话框
        /// </summary>
        public static async Task<ContentDialogResult> ShowCustomAsync(
            string message,
            string title,
            string primaryButton,
            string closeButton = "取消",
            string secondaryButton = null)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = CreateWrappedText(message),
                PrimaryButtonText = primaryButton,
                CloseButtonText = closeButton,
                DefaultButton = ContentDialogButton.Primary
            };

            if (!string.IsNullOrEmpty(secondaryButton))
            {
                dialog.SecondaryButtonText = secondaryButton;
            }

            return await ShowInternalAsync(dialog);
        }

        /// <summary>
        /// 显示"添加自定义按钮"的对话框
        /// </summary>
        /// <returns>用户填写的按钮信息；取消或输入无效时返回 null</returns>
        public static async Task<CustomButton> ShowAddCustomDialogAsync()
        {
            var content = new Add_DialogContent();
            var dialog = new ContentDialog
            {
                Title = "添加自定义按钮",
                PrimaryButtonText = "添加",
                CloseButtonText = "取消",
                Content = content,
                DefaultButton = ContentDialogButton.Primary,
                IsPrimaryButtonEnabled = false // 初始禁用添加按钮
            };

            // 设置对话框引用
            content.Dialog = dialog;

            var result = await ShowInternalAsync(dialog);
            if (result != ContentDialogResult.Primary)
            {
                return null;
            }

            var buttonName = content.ButtonNameTextBox.Text;
            var folderPath = content.FolderPathTextBox.Text;
            if (string.IsNullOrWhiteSpace(buttonName) || string.IsNullOrWhiteSpace(folderPath))
            {
                return null;
            }

            return new CustomButton { Name = buttonName, Path = folderPath };
        }

        /// <summary>
        /// 显示"删除自定义按钮"的对话框
        /// </summary>
        /// <returns>是否至少删除了一项</returns>
        public static async Task<bool> ShowDeleteCustomDialogAsync()
        {
            var content = new Delete_DialogContent();
            bool deleted = false;

            // 记录删除完成状态，由调用方决定是否刷新列表
            content.DeleteCompleted += (_, _) => deleted = true;

            var dialog = new ContentDialog
            {
                Title = "删除自定义文件夹",
                PrimaryButtonText = "关闭",
                DefaultButton = ContentDialogButton.Primary,
                Content = content
            };

            await ShowInternalAsync(dialog);
            return deleted;
        }

        /// <summary>
        /// 显示添加模板类别对话框
        /// </summary>
        /// <returns>用户填写的类别信息；取消或未生成类别文本时返回 null</returns>
        public static async Task<CategoriesDialogResult> ShowCategoriesDialogAsync()
        {
            var content = new Add_Categories();
            var dialog = new ContentDialog
            {
                Title = "添加模板类别",
                PrimaryButtonText = "保存",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                Content = content
            };

            var result = await ShowInternalAsync(dialog);
            if (result != ContentDialogResult.Primary)
            {
                return null;
            }

            var categoriesText = content.ViewModel.GeneratedCategoriesText;
            if (string.IsNullOrEmpty(categoriesText))
            {
                await ShowInfoAsync("没有生成类别文本，请先填写必要信息并点击'生成Categories文本'按钮。", "提示");
                return null;
            }

            return new CategoriesDialogResult(categoriesText, content.ViewModel.IconPath, content.ViewModel.CategoryKey);
        }

        /// <summary>
        /// 创建带图标的消息内容
        /// </summary>
        private static StackPanel CreateMessageContent(string glyph, string message)
        {
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };

            var icon = new FontIcon
            {
                Glyph = glyph,
                FontFamily = new FontFamily("Segoe Fluent Icons"),
                FontSize = 20,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            stackPanel.Children.Add(icon);
            stackPanel.Children.Add(CreateWrappedText(message));
            return stackPanel;
        }

        /// <summary>
        /// 创建自动换行的文本内容，避免长文本撑宽对话框
        /// </summary>
        private static TextBlock CreateWrappedText(string message)
        {
            return new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = MessageMaxWidth,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
