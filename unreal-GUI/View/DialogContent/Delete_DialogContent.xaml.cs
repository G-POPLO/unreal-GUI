using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;


namespace unreal_GUI.Model
{
    /// <summary>
    /// ContentDialogContent.xaml 的交互逻辑
    /// </summary>
    public partial class Delete_DialogContent : UserControl
    {
        // 定义删除完成事件
        public event EventHandler DeleteCompleted;

        public Delete_DialogContent()
        {
            InitializeComponent();
            LoadCustomButtons();
        }

        private void LoadCustomButtons()
        {
            if (File.Exists(AppPaths.SettingsFilePath))
            {
                try
                {
                    var json = File.ReadAllText(AppPaths.SettingsFilePath);
                    var settings = JsonSerializer.Deserialize<SettingsData>(json);
                    ButtonsListBox.ItemsSource = settings?.CustomButtons ?? [];
                }
                catch (Exception)
                {
                    // 如果JSON文件损坏或读取失败，初始化为空列表
                    ButtonsListBox.ItemsSource = new List<CustomButton>();
                }
            }
            else
            {
                ButtonsListBox.ItemsSource = new List<CustomButton>();
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            // 从JSON文件中删除相应的条目
            if (ButtonsListBox.SelectedItem is not CustomButton selectedItem)
            {
                return;
            }

            try
            {
                if (!File.Exists(AppPaths.SettingsFilePath))
                {
                    return;
                }

                // 读取现有设置
                var json = File.ReadAllText(AppPaths.SettingsFilePath);
                var settings = JsonSerializer.Deserialize<SettingsData>(json);

                // 配置内容为字面量 null 或缺少字段时直接结束，避免空引用异常
                if (settings?.CustomButtons == null)
                {
                    MessageBox.Show("配置文件内容无效，无法删除。请检查 settings.json。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 删除选中的条目
                settings.CustomButtons.RemoveAll(item => item.Name == selectedItem.Name);

                // 保存更新后的设置
                var jsonSettings = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(AppPaths.SettingsFilePath, jsonSettings);

                // 更新 ListBox 的数据源
                ButtonsListBox.ItemsSource = null;
                ButtonsListBox.ItemsSource = settings.CustomButtons;

                // 触发删除完成事件
                DeleteCompleted?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"删除失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}