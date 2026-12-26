﻿using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace unreal_GUI.Model
{
    internal class JsonConfig
    { }

    /// <summary>
    /// 应用运行期固定路径
    /// </summary>
    public static class AppPaths
    {
        /// <summary>
        /// settings.json 的唯一位置。
        /// </summary>
        public static string SettingsFilePath { get; } = Path.Combine(AppContext.BaseDirectory, "settings.json");
    }

    /// <summary>
    /// settings.json 读写
    /// </summary>
    public static class SettingsStore
    {
        private static readonly JsonSerializerOptions IndentedOptions = new() { WriteIndented = true };

        /// <summary>
        /// 读取设置；文件不存在时返回默认设置，内容损坏时抛出异常
        /// </summary>
        public static SettingsData Load()
        {
            if (!File.Exists(AppPaths.SettingsFilePath))
            {
                return new SettingsData();
            }

            var json = File.ReadAllText(AppPaths.SettingsFilePath);
            return JsonSerializer.Deserialize<SettingsData>(json) ?? new SettingsData();
        }

        public static void Save(SettingsData settings)
        {
            var json = JsonSerializer.Serialize(settings, IndentedOptions);
            File.WriteAllText(AppPaths.SettingsFilePath, json);
        }
    }

    /// <summary>
    /// 设置数据类
    /// </summary>
    public partial class SettingsData : ObservableObject
    {
        [ObservableProperty]
        [JsonPropertyName("engines")]
        public partial List<EngineInfo> Engines { get; set; } = [];

        [ObservableProperty]
        [JsonPropertyName("customButtons")]
        public partial List<CustomButton> CustomButtons { get; set; } = [];

        [ObservableProperty]
        [JsonPropertyName("defaultOutputPath")]
        public partial string DefaultOutputPath { get; set; } = string.Empty;
    }


    /// <summary>
    /// 引擎信息类
    /// </summary>
    public partial class EngineInfo : ObservableObject
    {
        [ObservableProperty]
        [JsonPropertyName("path")]
        public partial string Path { get; set; } = string.Empty;

        [ObservableProperty]
        [JsonPropertyName("version")]
        public partial string Version { get; set; } = string.Empty;
    }



    /// <summary>
    /// 自定义按钮类
    /// </summary>
    public partial class CustomButton : ObservableObject
    {
        [ObservableProperty]
        [JsonPropertyName("name")]
        public partial string Name { get; set; } = string.Empty;

        [ObservableProperty]
        [JsonPropertyName("path")]
        public partial string Path { get; set; } = string.Empty;
}

/// <summary>
/// LauncherInstalled.dat 数据结构（Epic Games Launcher 安装列表）
/// </summary>
public class LauncherInstalledData
{
    [JsonPropertyName("InstallationList")]
    public List<LauncherInstalledEntry> InstallationList { get; set; } = [];
}

/// <summary>
/// LauncherInstalled.dat 中的单个条目
/// </summary>
public class LauncherInstalledEntry
{
    [JsonPropertyName("InstallLocation")]
    public string InstallLocation { get; set; } = string.Empty;

    [JsonPropertyName("ArtifactId")]
    public string ArtifactId { get; set; } = string.Empty;
}
}
