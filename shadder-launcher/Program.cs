using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ShadderLauncher
{
    public sealed class HardwareInfo
    {
        public string GpuFullName = "Dedicated GPU";
        public string GpuShortName = "GPU Detected";
        public int VramGb = 0;
        public string VramLabel = "Auto VRAM";
        public string CpuShortName = "Multi-Core CPU";
        public string CpuDetail = "";
        public int LogicalThreads = Environment.ProcessorCount;
        public int RamGb = 16;
        public string RamLabel = "16 GB RAM";
        public string RamSubLabel = "System Memory";
        public string OsName = "Windows 10";

        public static readonly HardwareInfo Current = Detect();

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        private static HardwareInfo Detect()
        {
            var hw = new HardwareInfo();
            try
            {
                // 1. GPU + 64-bit VRAM from Display Class registry (avoids 4 GB 32-bit WMI overflow)
                const string dispKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
                using (var root = Registry.LocalMachine.OpenSubKey(dispKey))
                {
                    if (root != null)
                    {
                        string bestName = null;
                        ulong bestBytes = 0;
                        foreach (string sub in root.GetSubKeyNames())
                        {
                            if (sub.Length != 4) continue;
                            try
                            {
                                using (var sk = root.OpenSubKey(sub))
                                {
                                    if (sk == null) continue;
                                    string desc = sk.GetValue("DriverDesc") as string;
                                    if (string.IsNullOrWhiteSpace(desc)) continue;
                                    if (desc.IndexOf("Microsoft Basic", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                    ulong mem = 0;
                                    object qw = sk.GetValue("HardwareInformation.qwMemorySize");
                                    if (qw is long) mem = (ulong)(long)qw;
                                    else if (qw is ulong) mem = (ulong)qw;
                                    else if (qw is byte[] && ((byte[])qw).Length >= 8) mem = BitConverter.ToUInt64((byte[])qw, 0);
                                    else
                                    {
                                        object ms = sk.GetValue("HardwareInformation.MemorySize");
                                        if (ms is int) mem = (uint)(int)ms;
                                        else if (ms is byte[] && ((byte[])ms).Length >= 4) mem = BitConverter.ToUInt32((byte[])ms, 0);
                                    }
                                    bool discrete = desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0
                                        || desc.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0
                                        || desc.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0
                                        || desc.IndexOf("Radeon RX", StringComparison.OrdinalIgnoreCase) >= 0
                                        || desc.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0;
                                    ulong score = mem + (discrete ? (1UL << 40) : 0UL);
                                    ulong bestScore = bestBytes + (bestName != null && (
                                        bestName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        bestName.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        bestName.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        bestName.IndexOf("Radeon RX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        bestName.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0) ? (1UL << 40) : 0UL);
                                    if (bestName == null || score > bestScore)
                                    {
                                        bestName = desc.Trim();
                                        bestBytes = mem;
                                    }
                                }
                            }
                            catch { }
                        }
                        if (!string.IsNullOrWhiteSpace(bestName))
                        {
                            hw.GpuFullName = bestName;
                            hw.GpuShortName = ShortenGpu(bestName);
                            if (bestBytes > 0)
                            {
                                hw.VramGb = (int)Math.Max(1, Math.Round(bestBytes / (1024.0 * 1024.0 * 1024.0)));
                                hw.VramLabel = hw.VramGb + " GB VRAM";
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                // 2. CPU Name + Threads
                using (var ck = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    string cpu = ck != null ? ck.GetValue("ProcessorNameString") as string : null;
                    if (!string.IsNullOrWhiteSpace(cpu))
                        hw.CpuShortName = ShortenCpu(cpu);
                }
                hw.LogicalThreads = Math.Max(2, Environment.ProcessorCount);
                hw.CpuDetail = hw.LogicalThreads + " Logical Threads";
            }
            catch { }

            try
            {
                // 3. System RAM
                var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref ms) && ms.ullTotalPhys > 0)
                {
                    hw.RamGb = (int)Math.Max(4, Math.Round(ms.ullTotalPhys / (1024.0 * 1024.0 * 1024.0)));
                    int availGb = (int)Math.Round(ms.ullAvailPhys / (1024.0 * 1024.0 * 1024.0));
                    hw.RamLabel = hw.RamGb + " GB RAM";
                    hw.RamSubLabel = availGb + " GB Available";
                }
            }
            catch { }

            try
            {
                // 4. OS Version (Windows 11 starts at build 22000)
                using (var ok = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (ok != null)
                    {
                        string buildStr = ok.GetValue("CurrentBuildNumber") as string;
                        int build;
                        if (int.TryParse(buildStr, out build) && build >= 22000) hw.OsName = "Windows 11";
                        else hw.OsName = "Windows 10";
                    }
                }
            }
            catch { }

            return hw;
        }

        private static string ShortenGpu(string name)
        {
            string s = name.Replace("NVIDIA GeForce ", "").Replace("AMD Radeon(TM) ", "Radeon ").Replace("AMD ", "").Replace(" GPU", "").Trim();
            return s.Length > 24 ? s.Substring(0, 24).Trim() : s;
        }

        private static string ShortenCpu(string name)
        {
            string s = Regex.Replace(name, @"\(R\)|\(TM\)|CPU|Processor|with Radeon.*|@.*", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            s = s.Replace("AMD ", "").Replace("Intel Core ", "Core ").Trim();
            return s.Length > 24 ? s.Substring(0, 24).Trim() : s;
        }
    }

    public class Config
    {
        public string GameExe = "";
        public string DataDir = "";
        public string CacheDir = "";
        public string LogDir = "";
        public string StreamlineDir = "";
        public string FidelityFxDir = "";

        public Config()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            DataDir = System.IO.Path.Combine(baseDir, "data");
            CacheDir = System.IO.Path.Combine(baseDir, "cache");
            LogDir = System.IO.Path.Combine(baseDir, "logs");
            StreamlineDir = System.IO.Path.Combine(baseDir, "sdk", "streamline");
            FidelityFxDir = System.IO.Path.Combine(baseDir, "sdk", "fidelityfx");

            // Smart auto-tuned defaults based on the user's detected GPU VRAM
            var hw = HardwareInfo.Current;
            V4SubrenderWorkers = Math.Min(8, Math.Max(4, hw.LogicalThreads / 2)).ToString(CultureInfo.InvariantCulture);
            if (hw.VramGb > 0 && hw.VramGb <= 6)
            {
                Preset = "6gb_balanced";
                ConsoleProfile = "series-s";
                DlssMode = "balanced";
                V4DlssPreset = "M";
                V4RayTracing = "reduced";
                V4StreamBudgetMb = "2150";
                V4RtPositionsMb = "192";
                V4TextureDetail = "1 level down";
                FrameGenType = "mvfg";
                Sharpen = "0.2";
            }
            else if (hw.VramGb > 6 && hw.VramGb <= 8)
            {
                Preset = "6gb_balanced";
                ConsoleProfile = "series-s";
                DlssMode = "balanced";
                V4DlssPreset = "M";
                V4RayTracing = "reduced";
                V4StreamBudgetMb = "2600";
                V4RtPositionsMb = "256";
                V4TextureDetail = "1 level down";
                FrameGenType = "mvfg";
                Sharpen = "0.2";
            }
            else if (hw.VramGb > 8)
            {
                Preset = "quality";
                ConsoleProfile = "series-x";
                DlssMode = "quality";
                V4DlssPreset = "M";
                V4RayTracing = "full";
                V4StreamBudgetMb = "default";
                V4RtPositionsMb = "512";
                V4TextureDetail = "full";
                V4CpuBoost = "off_stock";
                FrameGenType = "mvfg";
                Sharpen = "0.2";
            }
        }

        public string Preset = "6gb_balanced";
        public string ConsoleProfile = "series-s";
        public string RenderRes = "540";
        public string DlssMode = "balanced";
        public string DlssPreset = "k";
        public string MipBias = "auto-soft";
        public string FrameGenType = "mvfg";
        public string FrameGenX = "2";
        public string FpsCap = "60";
        public string Sharpen = "0.2";
        public bool ShowHudPanel = true;
        public bool ShowFpsLine = true;

        public string TextureQuality = "half";
        public string PoolSmall = "auto";
        public string OwnCardTexMb = "1536";
        public string TexPark = "1";
        public string TexParkPercent = "88";
        public bool StreamRetire = true;

        public string Ambient = "0.85";
        public string AmbientAir = "0.65";
        public bool ChromaScrub = true;
        public bool AmbientSpecular = false;
        public bool BvhMiss = true;
        public bool NanScrub = true;
        public string ShadowLift = "0.04";

        public bool HeapHooks = true;
        public bool AskJoinCost = true;
        public bool TitlePriorityCap = true;
        public string PageBuffers = "3";
        public bool HighProcessPriority = true;
        public string ExtraSwitches = "";
        public string EngineCore = "v4_cnf";
        public string V4CardBudgetMb = "default";
        public string V4StreamBudgetMb = "2150";
        public string V4SubrenderWorkers = "8";
        public string V4RtPositionsMb = "192";
        public string V4DlssPreset = "M";
        public string V4Resolution = "1920x1080";
        public string V4TextureDetail = "1 level down";
        public string V4CpuBoost = "balanced_console";
        public string V4DisplayMode = "fullscreen";
        public string V4RayTracing = "reduced";
        public bool AutoNvShaderHeap = true;

        public void Save(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Shadder Launcher Configuration");
            sb.AppendLine("GameExe=" + GameExe);
            sb.AppendLine("DataDir=" + DataDir);
            sb.AppendLine("CacheDir=" + CacheDir);
            sb.AppendLine("LogDir=" + LogDir);
            sb.AppendLine("StreamlineDir=" + StreamlineDir);
            sb.AppendLine("FidelityFxDir=" + FidelityFxDir);
            sb.AppendLine("Preset=" + Preset);
            sb.AppendLine("ConsoleProfile=" + ConsoleProfile);
            sb.AppendLine("RenderRes=" + RenderRes);
            sb.AppendLine("DlssMode=" + DlssMode);
            sb.AppendLine("DlssPreset=" + DlssPreset);
            sb.AppendLine("MipBias=" + MipBias);
            sb.AppendLine("FrameGenType=" + FrameGenType);
            sb.AppendLine("FrameGenX=" + FrameGenX);
            sb.AppendLine("FpsCap=" + FpsCap);
            sb.AppendLine("Sharpen=" + Sharpen);
            sb.AppendLine("ShowHudPanel=" + (ShowHudPanel ? "1" : "0"));
            sb.AppendLine("ShowFpsLine=" + (ShowFpsLine ? "1" : "0"));
            sb.AppendLine("TextureQuality=" + TextureQuality);
            sb.AppendLine("PoolSmall=" + PoolSmall);
            sb.AppendLine("OwnCardTexMb=" + OwnCardTexMb);
            sb.AppendLine("TexPark=" + TexPark);
            sb.AppendLine("TexParkPercent=" + TexParkPercent);
            sb.AppendLine("StreamRetire=" + (StreamRetire ? "1" : "0"));
            sb.AppendLine("Ambient=" + Ambient);
            sb.AppendLine("AmbientAir=" + AmbientAir);
            sb.AppendLine("ChromaScrub=" + (ChromaScrub ? "1" : "0"));
            sb.AppendLine("AmbientSpecular=" + (AmbientSpecular ? "1" : "0"));
            sb.AppendLine("BvhMiss=" + (BvhMiss ? "1" : "0"));
            sb.AppendLine("NanScrub=" + (NanScrub ? "1" : "0"));
            sb.AppendLine("ShadowLift=" + ShadowLift);
            sb.AppendLine("HeapHooks=" + (HeapHooks ? "1" : "0"));
            sb.AppendLine("AskJoinCost=" + (AskJoinCost ? "1" : "0"));
            sb.AppendLine("TitlePriorityCap=" + (TitlePriorityCap ? "1" : "0"));
            sb.AppendLine("PageBuffers=" + PageBuffers);
            sb.AppendLine("HighProcessPriority=" + (HighProcessPriority ? "1" : "0"));
            sb.AppendLine("ExtraSwitches=" + ExtraSwitches.Replace("\r", "").Replace("\n", " "));
            sb.AppendLine("EngineCore=" + EngineCore);
            sb.AppendLine("V4CardBudgetMb=" + V4CardBudgetMb);
            sb.AppendLine("V4StreamBudgetMb=" + V4StreamBudgetMb);
            sb.AppendLine("V4SubrenderWorkers=" + V4SubrenderWorkers);
            sb.AppendLine("V4RtPositionsMb=" + V4RtPositionsMb);
            sb.AppendLine("V4DlssPreset=" + V4DlssPreset);
            sb.AppendLine("V4Resolution=" + V4Resolution);
            sb.AppendLine("V4TextureDetail=" + V4TextureDetail);
            sb.AppendLine("V4CpuBoost=" + V4CpuBoost);
            sb.AppendLine("V4DisplayMode=" + V4DisplayMode);
            sb.AppendLine("V4RayTracing=" + V4RayTracing);
            sb.AppendLine("AutoNvShaderHeap=" + (AutoNvShaderHeap ? "1" : "0"));
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        public static Config Load(string path)
        {
            var c = new Config();
            if (!File.Exists(path)) return c;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "GameExe": c.GameExe = v; break;
                    case "DataDir": c.DataDir = v; break;
                    case "CacheDir": c.CacheDir = v; break;
                    case "LogDir": c.LogDir = v; break;
                    case "StreamlineDir": c.StreamlineDir = v; break;
                    case "FidelityFxDir": c.FidelityFxDir = v; break;
                    case "Preset": c.Preset = v; break;
                    case "ConsoleProfile": c.ConsoleProfile = v; break;
                    case "RenderRes": c.RenderRes = v; break;
                    case "DlssMode": c.DlssMode = v; break;
                    case "DlssPreset": c.DlssPreset = v; break;
                    case "MipBias": c.MipBias = v; break;
                    case "FrameGenType": c.FrameGenType = v; break;
                    case "FrameGenX": c.FrameGenX = v; break;
                    case "FpsCap": c.FpsCap = v; break;
                    case "Sharpen": c.Sharpen = v; break;
                    case "ShowHudPanel": c.ShowHudPanel = v == "1"; break;
                    case "ShowFpsLine": c.ShowFpsLine = v == "1"; break;
                    case "TextureQuality": c.TextureQuality = v; break;
                    case "PoolSmall": c.PoolSmall = v; break;
                    case "OwnCardTexMb": c.OwnCardTexMb = v; break;
                    case "TexPark": c.TexPark = v; break;
                    case "TexParkPercent": c.TexParkPercent = v; break;
                    case "StreamRetire": c.StreamRetire = v == "1"; break;
                    case "Ambient": c.Ambient = v; break;
                    case "AmbientAir": c.AmbientAir = v; break;
                    case "ChromaScrub": c.ChromaScrub = v == "1"; break;
                    case "AmbientSpecular": c.AmbientSpecular = v == "1"; break;
                    case "BvhMiss": c.BvhMiss = v == "1"; break;
                    case "NanScrub": c.NanScrub = v == "1"; break;
                    case "ShadowLift": c.ShadowLift = v; break;
                    case "HeapHooks": c.HeapHooks = v == "1"; break;
                    case "AskJoinCost": c.AskJoinCost = v == "1"; break;
                    case "TitlePriorityCap": c.TitlePriorityCap = v == "1"; break;
                    case "PageBuffers": c.PageBuffers = v; break;
                    case "HighProcessPriority": c.HighProcessPriority = v == "1"; break;
                    case "ExtraSwitches": c.ExtraSwitches = v; break;
                    case "EngineCore": c.EngineCore = v; break;
                    case "V4CardBudgetMb": c.V4CardBudgetMb = v; break;
                    case "V4StreamBudgetMb": c.V4StreamBudgetMb = v; break;
                    case "V4SubrenderWorkers": c.V4SubrenderWorkers = v; break;
                    case "V4RtPositionsMb": c.V4RtPositionsMb = v; break;
                    case "V4DlssPreset": c.V4DlssPreset = v; break;
                    case "V4Resolution": c.V4Resolution = v; break;
                    case "V4TextureDetail": c.V4TextureDetail = v; break;
                    case "V4CpuBoost": c.V4CpuBoost = v; break;
                    case "V4DisplayMode": c.V4DisplayMode = v; break;
                    case "V4RayTracing": c.V4RayTracing = v; break;
                    case "AutoNvShaderHeap": c.AutoNvShaderHeap = v == "1"; break;
                }
            }
            return c;
        }
    }

    public class MainWindow : Window
    {
        private readonly string _rootDir;
        private readonly string _configPath;
        private readonly string _menuSettingsPath;
        private readonly string _enginePath;
        private Config _cfg;

        private readonly Dictionary<string, UIElement> _pages = new Dictionary<string, UIElement>();
        private readonly Dictionary<string, Border> _navItems = new Dictionary<string, Border>();
        private readonly Dictionary<string, TextBlock> _navLabels = new Dictionary<string, TextBlock>();
        private ContentControl _pageHost;
        private Border _subpageBackdrop;
        private TextBlock _homeStatusDotLabel;
        private TextBlock _telemetryText;
        private Border _toastBanner;
        private TextBlock _toastText;

        private ComboBox _cbConsole, _cbRes, _cbDlss, _cbDlssPreset, _cbMipBias, _cbFgType, _cbFgX, _cbFpsCap;
        private ComboBox _cbTexQuality, _cbPoolSmall, _cbOwnCardTex, _cbTexPark, _cbTexParkPct;
        private ComboBox _cbAmbient, _cbAmbientAir, _cbShadowLift, _cbPageBufs;
        private ComboBox _cbEngineCore, _cbV4DisplayMode, _cbV4RayTracing, _cbV4CardBudget, _cbV4StreamBudget, _cbV4Workers, _cbV4RtPos, _cbV4DlssPreset, _cbV4Res, _cbV4TexDetail, _cbV4CpuBoost;
        private CheckBox _chkHud, _chkFpsLine, _chkStreamRetire, _chkChromaScrub, _chkSpecular, _chkBvhMiss, _chkNanScrub;
        private CheckBox _chkHeapHooks, _chkAskJoin, _chkTitlePrio, _chkHighPrio, _chkAutoNvHeap;
        private Slider _slSharpen;
        private TextBlock _lblSharpen;
        private TextBox _txtExtra;
        private TextBox _txtGameExe, _txtDataDir, _txtCacheDir, _txtLogDir;
        private Border _cardBalanced, _cardUltra, _cardQuality;
        private bool _updatingUi;
        private string _activePage = "home";

        private static readonly Style ToggleStyle = BuildToggleStyle();
        private static readonly Style ComboStyle = BuildDarkComboStyle();

        private static SolidColorBrush B(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        private static Style BuildToggleStyle()
        {
            const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid Background='Transparent'>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width='*'/>
            <ColumnDefinition Width='Auto'/>
          </Grid.ColumnDefinitions>
          <ContentPresenter Grid.Column='0' VerticalAlignment='Center' Margin='0,0,16,0'/>
          <Border x:Name='Track' Grid.Column='1' Width='42' Height='22' CornerRadius='11'
                  Background='#26FFFFFF' BorderBrush='#38FFFFFF' BorderThickness='1' VerticalAlignment='Center'>
            <Ellipse x:Name='Knob' Width='16' Height='16' Fill='#E2E6F3' HorizontalAlignment='Left' Margin='2,0,2,0'/>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='Track' Property='Background'>
              <Setter.Value>
                <LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>
                  <GradientStop Color='#FF2E93' Offset='0'/>
                  <GradientStop Color='#C026D3' Offset='1'/>
                </LinearGradientBrush>
              </Setter.Value>
            </Setter>
            <Setter TargetName='Track' Property='BorderBrush' Value='#FF66B2'/>
            <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/>
            <Setter TargetName='Knob' Property='Fill' Value='#FFFFFF'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        private static Style BuildDarkComboStyle()
        {
            const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ComboBox'>
  <Setter Property='Foreground' Value='#F4F6FF'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton x:Name='ToggleButton' Focusable='False'
                        IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'
                        ClickMode='Press'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border x:Name='Bd' Background='#1B1829' BorderBrush='#3A3254' BorderThickness='1' CornerRadius='8' Padding='12,0,10,0'>
                  <Grid>
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition Width='*'/>
                      <ColumnDefinition Width='16'/>
                    </Grid.ColumnDefinitions>
                    <Path Grid.Column='1' Data='M 0 0 L 4 4 L 8 0' Stroke='#A8A1C2' StrokeThickness='1.5' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                  </Grid>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'>
                    <Setter TargetName='Bd' Property='BorderBrush' Value='#D946EF'/>
                    <Setter TargetName='Bd' Property='Background' Value='#241E38'/>
                  </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}'
                            VerticalAlignment='Center' HorizontalAlignment='Left' Margin='12,0,26,0'/>
          <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
            <Border Margin='0,4,0,0' Background='#161322' BorderBrush='#463B66' BorderThickness='1' CornerRadius='8' Padding='4'
                    MinWidth='{TemplateBinding ActualWidth}'>
              <ScrollViewer MaxHeight='220'>
                <StackPanel IsItemsHost='True'/>
              </ScrollViewer>
            </Border>
          </Popup>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Setter Property='ItemContainerStyle'>
    <Setter.Value>
      <Style TargetType='ComboBoxItem'>
        <Setter Property='Foreground' Value='#E4E7F5'/>
        <Setter Property='Padding' Value='10,6,10,6'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
          <Setter.Value>
            <ControlTemplate TargetType='ComboBoxItem'>
              <Border x:Name='ItemBd' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}'>
                <ContentPresenter/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property='IsHighlighted' Value='True'>
                  <Setter TargetName='ItemBd' Property='Background' Value='#38FF2E93'/>
                  <Setter Property='Foreground' Value='#FFFFFF'/>
                </Trigger>
                <Trigger Property='IsSelected' Value='True'>
                  <Setter TargetName='ItemBd' Property='Background' Value='#26C026D3'/>
                  <Setter Property='Foreground' Value='#FFFFFF'/>
                </Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Style>
    </Setter.Value>
  </Setter>
</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public MainWindow()
        {
            _rootDir = AppDomain.CurrentDomain.BaseDirectory;
            _configPath = System.IO.Path.Combine(_rootDir, "shadder-config.ini");
            _menuSettingsPath = System.IO.Path.Combine(_rootDir, "shadder-settings.txt");
            _enginePath = System.IO.Path.Combine(_rootDir, "engine", "shadder-engine.exe");
            _cfg = Config.Load(_configPath);
            // If user changed Resolution inside in-game F10 menu, reflect it in Launcher so it is never overwritten
            SyncResolutionFromV4SettingsIni();

            Title = "SHADDER — GTA VI";
            ImageSource appIcon = LoadImageResource(System.IO.Path.Combine(_rootDir, "assets", "shadder.ico"), "shadder.ico");
            if (appIcon != null) Icon = appIcon;
            Width = 1220;
            Height = 720;
            MinWidth = 1080;
            MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
            SyncControlsFromConfig();
            SelectPage("home");
            RefreshTelemetry();

            Loaded += (s, ev) =>
            {
                if (IsRunningFromTempArchive())
                {
                    MessageBox.Show(
                        "It looks like Shadder.exe was opened directly from inside a ZIP / RAR archive!\n\n" +
                        "Please extract the ENTIRE SHADDER-v9.0-Windows.zip to a normal folder first (for example C:\\SHADDER or D:\\SHADDER), then run Shadder.exe from the extracted folder.",
                        "SHADDER v9.0 — Extract ZIP First", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
        }

        private bool IsRunningFromTempArchive()
        {
            try
            {
                string root = (_rootDir ?? "").ToLowerInvariant();
                string temp = (System.IO.Path.GetTempPath() ?? "").ToLowerInvariant();
                if (!string.IsNullOrEmpty(temp) && root.StartsWith(temp, StringComparison.OrdinalIgnoreCase))
                    return true;
                return root.Contains("\\rar$ex") || root.Contains("\\temp1_") || root.Contains("\\7zo");
            }
            catch { return false; }
        }

        private static ImageSource LoadImageResource(string diskPath, string embeddedName)
        {
            // Load via MemoryStream + BitmapCacheOption.OnLoad so special path chars (#, %, Unicode)
            // or missing external assets\ folders NEVER render a black launcher background!
            try
            {
                if (!string.IsNullOrEmpty(diskPath) && File.Exists(diskPath))
                {
                    byte[] bytes = File.ReadAllBytes(diskPath);
                    using (var ms = new MemoryStream(bytes))
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = ms;
                        bmp.EndInit();
                        bmp.Freeze();
                        return bmp;
                    }
                }
            }
            catch { }

            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream(embeddedName))
                {
                    if (s != null)
                    {
                        using (var ms = new MemoryStream())
                        {
                            s.CopyTo(ms);
                            ms.Position = 0;
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.StreamSource = ms;
                            bmp.EndInit();
                            bmp.Freeze();
                            return bmp;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private void BuildUi()
        {
            var outer = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = B("#0C0914"),
                BorderBrush = B("#2C2342"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(10),
                ClipToBounds = true,
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.72, Color = Colors.Black }
            };

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(246) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Full-bleed background canvas spanning right column
            var rightCanvas = new Grid { ClipToBounds = true };
            Grid.SetColumn(rightCanvas, 1);

            ImageSource heroSource = LoadImageResource(System.IO.Path.Combine(_rootDir, "assets", "hero.jpg"), "hero.jpg");
            if (heroSource != null)
            {
                var bgImg = new Image
                {
                    Source = heroSource,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                rightCanvas.Children.Add(bgImg);
            }

            // Soft vignette for crisp typography over art
            rightCanvas.Children.Add(new Border
            {
                IsHitTestVisible = false,
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0.5),
                    EndPoint = new Point(1, 0.5),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(205, 11, 8, 19), 0.0),
                        new GradientStop(Color.FromArgb(120, 15, 10, 26), 0.42),
                        new GradientStop(Color.FromArgb(25, 15, 10, 26), 0.80),
                        new GradientStop(Color.FromArgb(65, 10, 7, 18), 1.0)
                    }
                }
            });

            // Frosted dim backdrop shown on non-home pages
            _subpageBackdrop = new Border
            {
                Background = B("#E00D0A18"),
                Visibility = Visibility.Collapsed
            };
            rightCanvas.Children.Add(_subpageBackdrop);

            // Drag strip across top of right pane
            var dragStrip = new Border { Height = 48, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
            dragStrip.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            rightCanvas.Children.Add(dragStrip);

            // Page host
            _pageHost = new ContentControl();
            rightCanvas.Children.Add(_pageHost);

            // Minimal floating window controls (top-right)
            var winControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 14, 18, 0)
            };
            winControls.Children.Add(MakeChromeBtn("\uE921", (s, e) => WindowState = WindowState.Minimized, false));
            winControls.Children.Add(MakeChromeBtn("\uE922", (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, false));
            winControls.Children.Add(MakeChromeBtn("\uE8BB", (s, e) => Close(), true));
            rightCanvas.Children.Add(winControls);

            // Floating toast notification
            _toastBanner = new Border
            {
                Background = B("#E61A142B"),
                BorderBrush = B("#88FF2E93"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 9, 16, 9),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 56, 22, 0),
                Opacity = 0,
                IsHitTestVisible = false
            };
            _toastText = new TextBlock { Foreground = Brushes.White, FontSize = 12 };
            _toastBanner.Child = _toastText;
            rightCanvas.Children.Add(_toastBanner);

            root.Children.Add(rightCanvas);

            // Sidebar (left column)
            var sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            // Build all pages
            _pages["home"] = BuildHomePage();
            _pages["presets"] = BuildPresetsPage();
            _pages["display"] = BuildDisplayPage();
            _pages["textures"] = BuildTexturesPage();
            _pages["lighting"] = BuildLightingPage();
            _pages["engine"] = BuildEnginePage();
            _pages["tools"] = BuildToolsPage();

            outer.Child = root;
            Content = outer;
        }

        private Button MakeChromeBtn(string glyph, RoutedEventHandler onClick, bool isClose)
        {
            var btn = new Button
            {
                Content = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center },
                Width = 34,
                Height = 28,
                Margin = new Thickness(4, 0, 0, 0),
                Background = Brushes.Transparent,
                Foreground = B("#CCFFFFFF"),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btn.MouseEnter += (s, e) => { btn.Background = isClose ? B("#CCDC2626") : B("#28FFFFFF"); btn.Foreground = Brushes.White; };
            btn.MouseLeave += (s, e) => { btn.Background = Brushes.Transparent; btn.Foreground = B("#CCFFFFFF"); };
            btn.Click += onClick;
            return btn;
        }

        private UIElement BuildSidebar()
        {
            var shell = new Border
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0.3, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromRgb(16, 12, 26), 0.0),
                        new GradientStop(Color.FromRgb(19, 13, 30), 0.72),
                        new GradientStop(Color.FromRgb(34, 14, 42), 1.0)
                    }
                },
                BorderBrush = B("#1FFFFFFF"),
                BorderThickness = new Thickness(0, 0, 1, 0)
            };

            var grid = new Grid();
            grid.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == shell || e.OriginalSource == grid) DragMove(); };

            // Subtle ambient neon glow ellipse at bottom-left
            var glow = new Ellipse
            {
                Width = 260,
                Height = 140,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(-60, 0, 0, 40),
                IsHitTestVisible = false,
                Fill = new RadialGradientBrush(Color.FromArgb(65, 255, 46, 147), Color.FromArgb(0, 255, 46, 147))
            };
            grid.Children.Add(glow);

            var dock = new DockPanel { Margin = new Thickness(18, 26, 18, 22) };

            // Brand header
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 30) };
            DockPanel.SetDock(brand, Dock.Top);

            // Stylized SVI icon badge
            ImageSource sviSource = LoadImageResource(System.IO.Path.Combine(_rootDir, "assets", "svi_icon.png"), "svi_icon.png");
            if (sviSource != null)
            {
                var icoBorder = new Border
                {
                    Width = 38,
                    Height = 38,
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 12, 0),
                    ClipToBounds = true,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 46, 147), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.5 }
                };
                icoBorder.Child = new Image { Source = sviSource, Stretch = Stretch.UniformToFill };
                brand.Children.Add(icoBorder);
            }
            else
            {
                var sBadge = new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 12, 0),
                    Background = new LinearGradientBrush(Color.FromRgb(255, 46, 147), Color.FromRgb(147, 51, 234), 45),
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 46, 147), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.55 }
                };
                sBadge.Child = new TextBlock
                {
                    Text = "SVI",
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Black,
                    FontStyle = FontStyles.Italic,
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                brand.Children.Add(sBadge);
            }

            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(new TextBlock { Text = "SHADDER", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 15.5 });
            brandText.Children.Add(new TextBlock { Text = "GTA VI Runtime & Optimizer", Foreground = B("#8A83A6"), FontSize = 10.5 });
            brand.Children.Add(brandText);
            dock.Children.Add(brand);

            // Bottom Save / Settings shortcut
            var bottomNav = MakeNavRow("tools", "\uE713", "Tools & Paths");
            DockPanel.SetDock(bottomNav, Dock.Bottom);
            dock.Children.Add(bottomNav);

            // Main nav list
            var navList = new StackPanel();
            navList.Children.Add(MakeNavRow("home", "\uE80F", "Home"));
            navList.Children.Add(MakeNavRow("presets", "\uE9E9", "Presets"));
            navList.Children.Add(MakeNavRow("display", "\uE7F4", "Display & DLSS"));
            navList.Children.Add(MakeNavRow("textures", "\uE81E", "Textures & VRAM"));
            navList.Children.Add(MakeNavRow("lighting", "\uE706", "Lighting & Visuals"));
            navList.Children.Add(MakeNavRow("engine", "\uE950", "Engine & Telemetry"));
            dock.Children.Add(navList);

            grid.Children.Add(dock);
            shell.Child = grid;
            return shell;
        }

        private Border MakeNavRow(string id, string iconGlyph, string label)
        {
            var pill = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 6),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = iconGlyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 14,
                Foreground = B("#C5BEDD"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 13, 0)
            });
            var txt = new TextBlock
            {
                Text = label,
                Foreground = B("#C5BEDD"),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(txt);
            pill.Child = row;

            pill.MouseEnter += (s, e) => { if (_activePage != id) pill.Background = B("#14FFFFFF"); };
            pill.MouseLeave += (s, e) => { if (_activePage != id) pill.Background = Brushes.Transparent; };
            pill.MouseLeftButtonUp += (s, e) => SelectPage(id);

            _navItems[id] = pill;
            _navLabels[id] = txt;
            return pill;
        }

        private void SelectPage(string id)
        {
            if (!_pages.ContainsKey(id)) return;
            _activePage = id;
            _subpageBackdrop.Visibility = id == "home" ? Visibility.Collapsed : Visibility.Visible;

            var page = _pages[id];
            page.Opacity = 0;
            _pageHost.Content = page;
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

            foreach (var kv in _navItems)
            {
                bool active = kv.Key == id;
                if (active)
                {
                    kv.Value.Background = new LinearGradientBrush(Color.FromArgb(140, 219, 39, 119), Color.FromArgb(55, 126, 34, 206), 0);
                    kv.Value.BorderBrush = B("#88FF4DA6");
                    kv.Value.Effect = new DropShadowEffect { Color = Color.FromRgb(236, 72, 153), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.35 };
                    _navLabels[kv.Key].Foreground = Brushes.White;
                    _navLabels[kv.Key].FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    kv.Value.Background = Brushes.Transparent;
                    kv.Value.BorderBrush = Brushes.Transparent;
                    kv.Value.Effect = null;
                    _navLabels[kv.Key].Foreground = B("#B8B1D1");
                    _navLabels[kv.Key].FontWeight = FontWeights.Medium;
                }
            }
            if (id == "engine" || id == "home") RefreshTelemetry();
        }

        private UIElement BuildHomePage()
        {
            var g = new Grid { Margin = new Thickness(44, 48, 36, 28) };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Left hero stack
            var hero = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 520 };

            // Stylized GTA VI Wordmark
            var logoBlock = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            logoBlock.Children.Add(new TextBlock
            {
                Text = "grand",
                Foreground = Brushes.White,
                FontSize = 44,
                FontWeight = FontWeights.Black,
                LineHeight = 40,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.75, Color = Colors.Black }
            });
            logoBlock.Children.Add(new TextBlock
            {
                Text = "theft",
                Foreground = Brushes.White,
                FontSize = 44,
                FontWeight = FontWeights.Black,
                LineHeight = 40,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.75, Color = Colors.Black }
            });
            var autoRow = new StackPanel { Orientation = Orientation.Horizontal };
            autoRow.Children.Add(new TextBlock
            {
                Text = "auto ",
                Foreground = Brushes.White,
                FontSize = 44,
                FontWeight = FontWeights.Black,
                LineHeight = 44,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.75, Color = Colors.Black }
            });
            autoRow.Children.Add(new TextBlock
            {
                Text = "VI",
                FontSize = 54,
                FontWeight = FontWeights.Black,
                Margin = new Thickness(2, -6, 0, 0),
                Foreground = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromRgb(168, 85, 247), 0.0),
                        new GradientStop(Color.FromRgb(255, 46, 147), 0.55),
                        new GradientStop(Color.FromRgb(251, 146, 60), 1.0)
                    }
                },
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 0, Opacity = 0.75, Color = Color.FromRgb(255, 46, 147) }
            });
            logoBlock.Children.Add(autoRow);
            hero.Children.Add(logoBlock);

            hero.Children.Add(new TextBlock
            {
                Text = "GTA VI PC Port",
                Foreground = Brushes.White,
                FontSize = 26,
                FontStyle = FontStyles.Italic,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 6)
            });
            hero.Children.Add(new TextBlock
            {
                Text = "Optimized Runtime   \u2022   Performance   \u2022   Visual Enhancements",
                Foreground = B("#D4CEE8"),
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 28)
            });

            // CTA Buttons row
            var btns = new StackPanel { Orientation = Orientation.Horizontal };

            var playBtn = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(32, 13, 34, 13),
                Cursor = Cursors.Hand,
                Background = new LinearGradientBrush(Color.FromRgb(244, 63, 142), Color.FromRgb(192, 38, 211), 0),
                BorderBrush = B("#99FF99CC"),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Color.FromRgb(244, 63, 142), BlurRadius = 22, ShadowDepth = 0, Opacity = 0.68 }
            };
            var playRow = new StackPanel { Orientation = Orientation.Horizontal };
            playRow.Children.Add(new TextBlock { Text = "\uE768", FontFamily = new FontFamily("Segoe MDL2 Assets"), Foreground = Brushes.White, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            playRow.Children.Add(new TextBlock { Text = "Play Game", Foreground = Brushes.White, FontSize = 14.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            playBtn.Child = playRow;
            playBtn.MouseLeftButtonUp += (s, e) => LaunchGame();
            playBtn.MouseEnter += (s, e) => playBtn.Opacity = 0.92;
            playBtn.MouseLeave += (s, e) => playBtn.Opacity = 1.0;
            btns.Children.Add(playBtn);

            var presetBtn = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(24, 13, 24, 13),
                Margin = new Thickness(14, 0, 0, 0),
                Cursor = Cursors.Hand,
                Background = B("#66130F22"),
                BorderBrush = B("#55FFFFFF"),
                BorderThickness = new Thickness(1)
            };
            var preRow = new StackPanel { Orientation = Orientation.Horizontal };
            preRow.Children.Add(new TextBlock { Text = "\uE9E9", FontFamily = new FontFamily("Segoe MDL2 Assets"), Foreground = B("#E6E1F5"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) });
            preRow.Children.Add(new TextBlock { Text = "Presets  \u203A", Foreground = B("#F4F2FF"), FontSize = 14, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
            presetBtn.Child = preRow;
            presetBtn.MouseLeftButtonUp += (s, e) => SelectPage("presets");
            presetBtn.MouseEnter += (s, e) => presetBtn.Background = B("#99211A3A");
            presetBtn.MouseLeave += (s, e) => presetBtn.Background = B("#66130F22");
            btns.Children.Add(presetBtn);

            hero.Children.Add(btns);
            Grid.SetRow(hero, 0);
            g.Children.Add(hero);

            // Bottom floating frosted-glass hardware status bar
            var hwBar = new Border
            {
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(22, 13, 22, 13),
                Background = B("#C8110C1E"),
                BorderBrush = B("#66EC4899"),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Color.FromRgb(192, 38, 211), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.28 }
            };

            var hwGrid = new Grid();
            for (int i = 0; i < 5; i++) hwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Col 0: Runtime v2.0 + Ready dot
            var rtStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            rtStack.Children.Add(new Border { Width = 3, Height = 28, CornerRadius = new CornerRadius(2), Background = B("#FF4DA6"), Margin = new Thickness(0, 0, 12, 0) });
            var rtText = new StackPanel();
            rtText.Children.Add(new TextBlock { Text = "v9.0", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13 });
            var readyRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            readyRow.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = B("#34D399"), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            _homeStatusDotLabel = new TextBlock { Text = "Ready to Play", Foreground = B("#A8A1C4"), FontSize = 11.5 };
            readyRow.Children.Add(_homeStatusDotLabel);
            rtText.Children.Add(readyRow);
            rtStack.Children.Add(rtText);
            Grid.SetColumn(rtStack, 0);
            hwGrid.Children.Add(rtStack);

            var hw = HardwareInfo.Current;
            AddHwCell(hwGrid, 1, "\uE7F4", hw.GpuShortName, hw.VramLabel);
            AddHwCell(hwGrid, 2, "\uE950", hw.CpuShortName, hw.CpuDetail);
            AddHwCell(hwGrid, 3, "\uE964", hw.RamLabel, hw.RamSubLabel);
            AddHwCell(hwGrid, 4, "\uE770", hw.OsName, "Agility 1.614");

            hwBar.Child = hwGrid;
            Grid.SetRow(hwBar, 1);
            g.Children.Add(hwBar);

            return g;
        }

        private void AddHwCell(Grid grid, int col, string glyph, string title, string sub)
        {
            var outer = new Border
            {
                BorderBrush = B("#22FFFFFF"),
                BorderThickness = new Thickness(1, 0, 0, 0),
                Padding = new Thickness(16, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                Foreground = B("#C7C0DF"),
                FontSize = 16,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 11, 0)
            });
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12.5 });
            sp.Children.Add(new TextBlock { Text = sub, Foreground = B("#968EB3"), FontSize = 11, Margin = new Thickness(0, 1, 0, 0) });
            row.Children.Add(sp);
            outer.Child = row;
            Grid.SetColumn(outer, col);
            grid.Children.Add(outer);
        }

        private UIElement BuildPresetsPage()
        {
            var hw = HardwareInfo.Current;
            var sp = MakePage("Optimization Presets", "One-click profiles auto-aware of your hardware (" + hw.GpuShortName + " \u2022 " + hw.VramLabel + " \u2022 " + hw.RamLabel + ").");

            _cardBalanced = MakePresetTile("6 GB / Laptop Balanced", "RECOMMENDED (6-8 GB)", "Series S \u2022 Clean Console RT + Med Sun \u2022 DLSS Balanced (Preset K + CAS) \u2022 2200 MB Stream Budget \u2022 Zero-Trail MVFG 2x (or DLSS+MFG)", () => ApplyPreset("6gb_balanced"));
            _cardUltra = MakePresetTile("Low-End Max FPS", "HIGHEST FPS", "Series S \u2022 Light LOD + Shadows \u2022 DLSS Performance (Preset M + CAS) \u2022 2000 MB Stream Budget \u2022 Lowest GPU & VRAM load", () => ApplyPreset("6gb_ultra"));
            _cardQuality = MakePresetTile("High-End Quality", "10 GB+ VRAM", "Series X \u2022 Full Console RTGI + RT Shadows \u2022 DLSS Quality (Preset M/K + CAS) \u2022 Default Stream Budget \u2022 Maximum sharpness", () => ApplyPreset("quality"));

            sp.Children.Add(_cardBalanced);
            sp.Children.Add(_cardUltra);
            sp.Children.Add(_cardQuality);

            return WrapScroll(sp);
        }

        private Border MakePresetTile(string title, string tag, string desc, Action onClick)
        {
            var card = new Border
            {
                Background = B("#88181326"),
                BorderBrush = B("#2EFFFFFF"),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20, 16, 20, 16),
                Margin = new Thickness(0, 0, 0, 12),
                Cursor = Cursors.Hand
            };
            var sp = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
            var badge = new Border
            {
                Background = B("#30FF2E93"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock { Text = tag, Foreground = B("#FF8CC6"), FontSize = 10, FontWeight = FontWeights.Bold };
            top.Children.Add(badge);
            sp.Children.Add(top);
            sp.Children.Add(new TextBlock { Text = desc, Foreground = B("#B2ABC9"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            card.Child = sp;

            card.MouseEnter += (s, e) => card.Background = B("#AA221A36");
            card.MouseLeave += (s, e) => card.Background = B("#88181326");
            card.MouseLeftButtonUp += (s, e) => onClick();
            return card;
        }

        private UIElement BuildDisplayPage()
        {
            var sp = MakePage("Display & DLSS", "Resolution scaling, NVIDIA Transformer K model, LOD mip sharpness, and AMD FSR 3 Frame Generation.");

            _cbConsole = MakeCombo(new[] { "series-s", "series-x" });
            _cbRes = MakeCombo(new[] { "360", "540", "626", "720", "1080", "1440" });
            _cbDlss = MakeCombo(new[] { "ultraperformance", "performance", "balanced", "quality", "dlaa", "off" });
            _cbDlssPreset = MakeCombo(new[] { "k", "default", "j", "m" });
            _cbMipBias = MakeCombo(new[] { "auto-soft", "auto", "0.0", "-0.5", "-1.0" });
            _cbFgType = MakeCombo(new[] { "mvfg", "fsr", "dlss", "off" });
            _cbFgX = MakeCombo(new[] { "2", "3", "4", "0" });
            _cbFpsCap = MakeCombo(new[] { "60", "30", "120", "1000" });

            AddSettingRow(sp, "Console Profile", "Series S uses lighter shaders & lower VRAM footprint", _cbConsole);
            AddSettingRow(sp, "Internal Render Height", "540p -> 1080p via DLSS Performance is ideal for 6 GB VRAM", _cbRes);
            AddSettingRow(sp, "DLSS Super Resolution", "NVIDIA upscaling quality mode", _cbDlss);
            AddSettingRow(sp, "DLSS Model Preset", "K (Transformer) gives crispest detail at 540p", _cbDlssPreset);
            AddSettingRow(sp, "Texture Mip LOD Bias", "auto-soft eliminates soft upscaled roads without shimmer", _cbMipBias);
            AddSettingRow(sp, "Frame Generation", "mvfg = zero-trail built-in 2x-4x • dlss = Streamline DLSS-G (auto-loads MFG-Unlocker on RTX 20/30) • fsr = AMD FSR 3", _cbFgType);
            var btnMfgInstall = new Button
            {
                Content = "Install / Update MFG Unlocker (RTX 20/30)",
                Padding = new Thickness(14, 6, 14, 6),
                Foreground = Brushes.White,
                Background = B("#FF2E93"),
                BorderBrush = B("#55FFFFFF"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12
            };
            btnMfgInstall.Click += (s, e) => InstallMfgUnlockerAsync(btnMfgInstall);
            AddSettingRow(sp, "MFG Unlocker (RTX 20/30)", "Downloads SHA-256-verified dashdogy/MFG-Unlocker (MIT) into engine-v4\\mfg\\winmm.dll for zero-trail DLSS FG", btnMfgInstall);
            AddSettingRow(sp, "Frame Gen Multiplier", "2 = 2x Frame Generation (0 disables)", _cbFgX);
            AddSettingRow(sp, "Frame Rate Cap", "60 prevents menu runaway; 1000 = uncapped", _cbFpsCap);

            var sharpBox = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _slSharpen = new Slider { Minimum = 0, Maximum = 1.0, Width = 148, TickFrequency = 0.05, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            _lblSharpen = new TextBlock { Text = "0.00", Foreground = B("#FF78BE"), Width = 38, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _slSharpen.ValueChanged += (s, e) => { _lblSharpen.Text = _slSharpen.Value.ToString("0.00", CultureInfo.InvariantCulture); MarkCustom(); };
            sharpBox.Children.Add(_slSharpen);
            sharpBox.Children.Add(_lblSharpen);
            AddSettingRow(sp, "NIS Sharpening", "Post-upscale sharpening (0.00 off, 0.25 subtle)", sharpBox);

            _chkHud = MakeToggle("Show F3 Live Stats HUD on Startup");
            _chkFpsLine = MakeToggle("Show Top-Left FPS / Frame Gen Counter");
            sp.Children.Add(WrapGlassCard(_chkHud, _chkFpsLine));

            return WrapScroll(sp);
        }

        private UIElement BuildTexturesPage()
        {
            var sp = MakePage("Textures & 6 GB VRAM", "Prevents DXGI local VRAM from exceeding 5,226 MB so render targets stay in fast GDDR6.");

            _cbTexQuality = MakeCombo(new[] { "half", "low", "medium", "high", "full" });
            _cbPoolSmall = MakeCombo(new[] { "auto", "1", "0" });
            _cbOwnCardTex = MakeCombo(new[] { "1536", "1280", "1024", "0" });
            _cbTexPark = MakeCombo(new[] { "1", "0" });
            _cbTexParkPct = MakeCombo(new[] { "88", "84", "78", "72", "68" });

            AddSettingRow(sp, "Texture Quality", "Half = sharp & balanced; Low = fastest open-world frame time", _cbTexQuality);
            AddSettingRow(sp, "4 KiB Small-Texture Pool", "auto packs small textures in dedicated 4 KiB blocks (~2.4 GB saved)", _cbPoolSmall);
            AddSettingRow(sp, "On-Card Texture Cap (MB)", "1280 MB keeps render targets & FSR safely inside 6 GB VRAM", _cbOwnCardTex);
            AddSettingRow(sp, "Texture Park Mode", "1 = safe PC RAM overflow (do not use mode 2)", _cbTexPark);
            AddSettingRow(sp, "FSR Park Target (%)", "DXGI budget target before parking overflow textures", _cbTexParkPct);

            _chkStreamRetire = MakeToggle("Fence-Gated 64 KiB Stream Retire (Reclaims unmapped textures cleanly)");
            sp.Children.Add(WrapGlassCard(_chkStreamRetire));

            return WrapScroll(sp);
        }

        private UIElement BuildLightingPage()
        {
            var sp = MakePage("Lighting & Visuals", "Tames indoor white fog, balances dusk exteriors, and scrubs unbuilt-BVH chromatic spikes.");

            _cbAmbient = MakeCombo(new[] { "0.85", "0.8", "0.6", "1.0", "0" });
            _cbAmbientAir = MakeCombo(new[] { "0.65", "0.7", "0.55", "1.0", "0" });
            _cbShadowLift = MakeCombo(new[] { "0.04", "0", "0.10", "0.15", "0.3" });

            AddSettingRow(sp, "Indirect Light Estimate", "0.8 keeps interiors & shaded streets naturally lit", _cbAmbient);
            AddSettingRow(sp, "Indoor Air Haze Cap", "0.7 removes washed-out white fog inside interiors", _cbAmbientAir);
            AddSettingRow(sp, "Shadow Lift", "Optional dark-area floor lift (0 = natural contrast)", _cbShadowLift);

            _chkChromaScrub = MakeToggle("Chromatic Probe Scrub (Removes acid-green / cyan / magenta spikes)");
            _chkSpecular = MakeToggle("Reflection Estimate (Experimental — leave off if cars tint green)");
            _chkBvhMiss = MakeToggle("BVH Miss Guard (Blocks unbuilt ray-tracing structure garbage)");
            _chkNanScrub = MakeToggle("NaN / Inf Color Scrub (Prevents spreading black bloom blobs)");
            sp.Children.Add(WrapGlassCard(_chkChromaScrub, _chkSpecular, _chkBvhMiss, _chkNanScrub));

            return WrapScroll(sp);
        }

        private UIElement BuildEnginePage()
        {
            var sp = MakePage("Engine & Telemetry", "Low-level CPU scheduling, descriptor heap write hooks, and last-session performance telemetry.");

            var teleCard = new Border
            {
                Background = B("#88181326"),
                BorderBrush = B("#44EC4899"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 14, 18, 14),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var tsp = new StackPanel();
            tsp.Children.Add(new TextBlock { Text = "LAST PLAY SESSION TELEMETRY", Foreground = B("#FF78BE"), FontSize = 11, FontWeight = FontWeights.Bold });
            _telemetryText = new TextBlock { Text = "Scanning latest log...", Foreground = B("#DCD7EE"), FontSize = 12.5, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            tsp.Children.Add(_telemetryText);
            teleCard.Child = tsp;
            sp.Children.Add(teleCard);

            _cbEngineCore = MakeCombo(new[] { "v4_cnf", "v3_darner" });
            _cbV4DisplayMode = MakeCombo(new[] { "fullscreen", "windowed" });
            _cbV4RayTracing = MakeCombo(new[] { "full", "reduced", "off" });
            _cbV4Res = MakeCombo(new[] { "1920x1200", "1680x1050", "1440x900", "2560x1600", "2560x1440", "1920x1080", "1664x936", "1280x720", "default" });
            _cbV4TexDetail = MakeCombo(new[] { "full", "1 level down", "2 levels down" });
            _cbV4CpuBoost = MakeCombo(new[] { "balanced_console", "max_fps", "off_stock" });
            _cbV4DlssPreset = MakeCombo(new[] { "M", "K", "E" });
            _cbV4CardBudget = MakeCombo(new[] { "default", "4500", "4400", "4350", "4200" });
            _cbV4StreamBudget = MakeCombo(new[] { "default", "1536", "1650", "1800", "1950", "2000", "2150", "2200", "2400", "2800", "3200" });
            _cbV4Workers = MakeCombo(new[] { "8", "7", "6", "5", "4" });
            _cbV4RtPos = MakeCombo(new[] { "192", "256", "384", "512" });
            AddSettingRow(sp, "Active Engine Core", "v4_cnf = SHADDER v9.0 (DILIH 1.2.4.2 Perf + Oldest-First DirectStorage + Scoped Copy Barriers + Batch Transitions + BindFast + WC-Keep + 384 MB Card Slabs + Fat LTO)", _cbEngineCore);
            AddSettingRow(sp, "Display Mode (F11 / Alt+Enter)", "fullscreen = Frameless Borderless Fullscreen (edge-to-edge, no black borders) | windowed = Resizable window (press F11 or Alt+Enter anytime)", _cbV4DisplayMode);
            AddSettingRow(sp, "Ray Tracing Profile", "full = console RTGI + RT shadows (10+ GB GPUs) | reduced = clean RTGI + Medium Sun / Low BVH (+FPS & -VRAM on 6-8 GB GPUs) | off = lightest RT", _cbV4RayTracing);
            AddSettingRow(sp, "Output Resolution (Also in F10 Menu)", "1920x1080 = crisp edge-to-edge fullscreen | also editable in-game via F10 -> Picture -> Resolution", _cbV4Res);
            AddSettingRow(sp, "Texture Detail", "full = native sharp console textures | 1 level down = extra VRAM cushion for 4-6 GB cards", _cbV4TexDetail);
            AddSettingRow(sp, "CPU Draw-Call & Stutter Boost", "balanced_console = native crisp LOD + clean shadows & zero extra HD vehicle bloat | max_fps = 0.75x LOD | off_stock = stock", _cbV4CpuBoost);
            AddSettingRow(sp, "DLSS Model Preset", "M = DLSS 4 Transformer v2 (best for Balanced/Performance: eliminates fast-car ghost trails & faster GPU) | K = DLAA Transformer | E = Fast CNN", _cbV4DlssPreset);
            AddSettingRow(sp, "VRAM Budget (--card-budget)", "default = uses Windows' real VRAM budget so kept-texture cache works without eviction thrash", _cbV4CardBudget);
            AddSettingRow(sp, "Stream Budget (MB)", "2150 MB (6 GB GPUs: crisp trees, buildings & roads with zero blob LODs) | 2600 MB (8 GB) | default (10+ GB)", _cbV4StreamBudget);
            AddSettingRow(sp, "Subrender Threads", "Number of draw-recording worker threads (auto-sized to your CPU physical core count)", _cbV4Workers);
            AddSettingRow(sp, "Sparse RT Positions (MB)", "256 MB keeps DXR positions mapped cleanly without overflow", _cbV4RtPos);

            _cbPageBufs = MakeCombo(new[] { "3", "4", "0" });
            AddSettingRow(sp, "v3 Page Buffers Mode", "Mode 3 = sparse reserved buffer pages (Legacy v3 core only)", _cbPageBufs);

            _chkAutoNvHeap = MakeToggle("Auto-Configure NVIDIA 1 GB Shader Heap (0x001ABC0F = 0x40000000, zero manual tools)");
            _chkHeapHooks = MakeToggle("v3 Descriptor Heap Write Hooks (Legacy v3 core)");
            _chkAskJoin = MakeToggle("v3 Cost-Based Write-Watch Batching (Legacy v3 core)");
            _chkTitlePrio = MakeToggle("v3 Cap Title Thread Priority (Legacy v3 core)");
            _chkHighPrio = MakeToggle("Launch Engine at High OS Priority");
            sp.Children.Add(WrapGlassCard(_chkAutoNvHeap, _chkHeapHooks, _chkAskJoin, _chkTitlePrio, _chkHighPrio));

            var extraCard = new Border
            {
                Background = B("#88181326"),
                BorderBrush = B("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 8, 0, 0)
            };
            var esp = new StackPanel();
            esp.Children.Add(new TextBlock { Text = "CUSTOM EXTRA SWITCHES (SPACE-SEPARATED KEY=VALUE)", Foreground = B("#9B93B8"), FontSize = 10.5, FontWeight = FontWeights.Bold });
            _txtExtra = new TextBox
            {
                Background = B("#120E1E"),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderBrush = B("#383052"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 8, 0, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };
            _txtExtra.TextChanged += (s, e) => MarkCustom();
            esp.Children.Add(_txtExtra);
            extraCard.Child = esp;
            sp.Children.Add(extraCard);

            return WrapScroll(sp);
        }

        private UIElement BuildToolsPage()
        {
            var sp = MakePage("Tools & Paths", "Choose where Shadder keeps your game executable, saves, shader cache, and logs.");

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            actions.Children.Add(MakeGlassActionBtn("Save Profile Now", () => { SaveAll(); Toast("Saved shadder-config.ini & shadder-settings.txt"); }));
            actions.Children.Add(MakeGlassActionBtn("Apply NVIDIA 1 GB Heap", () => { EnsureNvidiaShaderHeap(true); }));
            actions.Children.Add(MakeGlassActionBtn("Open Logs", () => { ReadControlsIntoConfig(); OpenFolder(_cfg.LogDir); }));
            actions.Children.Add(MakeGlassActionBtn("Open Saves", () => { ReadControlsIntoConfig(); OpenFolder(_cfg.DataDir); }));
            actions.Children.Add(MakeGlassActionBtn("Reset Local Folders", () =>
            {
                _cfg.DataDir = System.IO.Path.Combine(_rootDir, "data");
                _cfg.CacheDir = System.IO.Path.Combine(_rootDir, "cache");
                _cfg.LogDir = System.IO.Path.Combine(_rootDir, "logs");
                SyncControlsFromConfig();
                SaveAll();
                Toast("Paths reset to local Shadder folders");
            }));
            sp.Children.Add(actions);

            var pathsCard = WrapGlassCard(
                MakePathLine("Bundled Engine Binary (Read-Only)", _enginePath),
                MakeEditablePathRow("Game Executable (game_scarlett_master.exe)", out _txtGameExe, true),
                MakeEditablePathRow("Saves & Data Folder", out _txtDataDir, false),
                MakeEditablePathRow("Shader & Pipeline Cache Folder", out _txtCacheDir, false),
                MakeEditablePathRow("Play Logs Folder", out _txtLogDir, false)
            );
            sp.Children.Add(pathsCard);

            return WrapScroll(sp);
        }

        private UIElement MakeEditablePathRow(string label, out TextBox box, bool isExeFile)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 7, 0, 7) };
            sp.Children.Add(new TextBlock { Text = label.ToUpperInvariant(), Foreground = B("#8F87AD"), FontSize = 10, FontWeight = FontWeights.Bold });

            var g = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tb = new TextBox
            {
                Background = B("#120E1E"),
                Foreground = B("#F2EFFC"),
                CaretBrush = Brushes.White,
                BorderBrush = B("#383052"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, 0);
            g.Children.Add(tb);

            var browse = new Border
            {
                Background = B("#26FFFFFF"),
                BorderBrush = B("#40FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(14, 7, 14, 7),
                Margin = new Thickness(8, 0, 0, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            browse.Child = new TextBlock { Text = "Browse...", Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold };
            browse.MouseEnter += (s, e) => { browse.Background = B("#40FF2E93"); browse.BorderBrush = B("#AAFF4DA6"); };
            browse.MouseLeave += (s, e) => { browse.Background = B("#26FFFFFF"); browse.BorderBrush = B("#40FFFFFF"); };
            browse.MouseLeftButtonUp += (s, e) =>
            {
                if (isExeFile)
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog
                    {
                        Title = "Select GTA VI Game Executable (game_scarlett_master.exe)",
                        Filter = "Executable Files (*.exe)|*.exe|All Files (*.*)|*.*",
                        FileName = "game_scarlett_master.exe"
                    };
                    if (!string.IsNullOrWhiteSpace(tb.Text) && Directory.Exists(System.IO.Path.GetDirectoryName(tb.Text)))
                        dlg.InitialDirectory = System.IO.Path.GetDirectoryName(tb.Text);
                    if (dlg.ShowDialog() == true)
                    {
                        tb.Text = dlg.FileName;
                        SaveAll();
                        Toast("Updated game path");
                    }
                }
                else
                {
                    using (var fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.Description = "Choose " + label;
                        fbd.ShowNewFolderButton = true;
                        if (!string.IsNullOrWhiteSpace(tb.Text) && Directory.Exists(tb.Text))
                            fbd.SelectedPath = tb.Text;
                        if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            tb.Text = fbd.SelectedPath;
                            SaveAll();
                            Toast("Updated " + label);
                        }
                    }
                }
            };
            Grid.SetColumn(browse, 1);
            g.Children.Add(browse);

            sp.Children.Add(g);
            box = tb;
            return sp;
        }

        private Border MakeGlassActionBtn(string label, Action onClick)
        {
            var b = new Border
            {
                Background = B("#991B152C"),
                BorderBrush = B("#40FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(16, 10, 16, 10),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = Cursors.Hand
            };
            b.Child = new TextBlock { Text = label, Foreground = Brushes.White, FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            b.MouseEnter += (s, e) => { b.Background = B("#CC2B1D47"); b.BorderBrush = B("#AAFF4DA6"); };
            b.MouseLeave += (s, e) => { b.Background = B("#991B152C"); b.BorderBrush = B("#40FFFFFF"); };
            b.MouseLeftButtonUp += (s, e) => onClick();
            return b;
        }

        private UIElement MakePathLine(string k, string v)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 5, 0, 5) };
            sp.Children.Add(new TextBlock { Text = k.ToUpperInvariant(), Foreground = B("#8F87AD"), FontSize = 10, FontWeight = FontWeights.Bold });
            sp.Children.Add(new TextBlock { Text = v, Foreground = B("#E6E2F5"), FontSize = 12.5, FontFamily = new FontFamily("Consolas"), Margin = new Thickness(0, 2, 0, 0) });
            return sp;
        }

        private StackPanel MakePage(string title, string subtitle)
        {
            var sp = new StackPanel { Margin = new Thickness(38, 42, 38, 30) };
            sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, FontSize = 24, FontWeight = FontWeights.Bold });
            sp.Children.Add(new TextBlock { Text = subtitle, Foreground = B("#A39BC0"), FontSize = 12.5, Margin = new Thickness(0, 4, 0, 20) });
            return sp;
        }

        private ScrollViewer WrapScroll(UIElement content)
        {
            return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        private ComboBox MakeCombo(string[] items)
        {
            var cb = new ComboBox { Width = 195, Height = 34, Style = ComboStyle };
            foreach (var it in items) cb.Items.Add(it);
            cb.SelectionChanged += (s, e) => MarkCustom();
            return cb;
        }

        private CheckBox MakeToggle(string label)
        {
            var chk = new CheckBox
            {
                Content = new TextBlock { Text = label, Foreground = B("#ECE9F8"), FontSize = 13 },
                Style = ToggleStyle,
                Margin = new Thickness(0, 7, 0, 7)
            };
            chk.Checked += (s, e) => MarkCustom();
            chk.Unchecked += (s, e) => MarkCustom();
            return chk;
        }

        private void AddSettingRow(StackPanel parent, string label, string hint, UIElement control)
        {
            var card = new Border
            {
                Background = B("#88181326"),
                BorderBrush = B("#22FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(18, 12, 18, 12),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
            left.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13.5 });
            left.Children.Add(new TextBlock { Text = hint, Foreground = B("#968EB3"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            card.Child = g;
            parent.Children.Add(card);
        }

        private Border WrapGlassCard(params UIElement[] items)
        {
            var card = new Border
            {
                Background = B("#88181326"),
                BorderBrush = B("#22FFFFFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(18, 10, 18, 10),
                Margin = new Thickness(0, 6, 0, 8)
            };
            var sp = new StackPanel();
            foreach (var it in items) sp.Children.Add(it);
            card.Child = sp;
            return card;
        }

        private void ApplyPreset(string preset)
        {
            _cfg.Preset = preset;
            if (preset == "6gb_balanced")
            {
                _cfg.ConsoleProfile = "series-s"; _cfg.RenderRes = "540"; _cfg.DlssMode = "balanced"; _cfg.DlssPreset = "m"; _cfg.V4DlssPreset = "M";
                _cfg.V4RayTracing = "reduced"; _cfg.V4StreamBudgetMb = "2150"; _cfg.V4RtPositionsMb = "192"; _cfg.V4SubrenderWorkers = "8"; _cfg.V4TextureDetail = "1 level down"; _cfg.V4CpuBoost = "balanced_console"; _cfg.Sharpen = "0.2";
                _cfg.MipBias = "auto-soft"; _cfg.FrameGenType = "mvfg"; _cfg.FrameGenX = "2"; _cfg.FpsCap = "60";
                _cfg.TextureQuality = "half"; _cfg.PoolSmall = "auto"; _cfg.OwnCardTexMb = "1280"; _cfg.TexPark = "1"; _cfg.TexParkPercent = "72";
                _cfg.Ambient = "0.8"; _cfg.AmbientAir = "0.7"; _cfg.ChromaScrub = true; _cfg.HeapHooks = true; _cfg.StreamRetire = true; _cfg.AskJoinCost = true; _cfg.TitlePriorityCap = true;
            }
            else if (preset == "6gb_ultra")
            {
                _cfg.ConsoleProfile = "series-s"; _cfg.RenderRes = "540"; _cfg.DlssMode = "performance"; _cfg.DlssPreset = "m"; _cfg.V4DlssPreset = "M";
                _cfg.V4RayTracing = "off"; _cfg.V4StreamBudgetMb = "2000"; _cfg.V4RtPositionsMb = "192"; _cfg.V4CpuBoost = "max_fps"; _cfg.Sharpen = "0.3";
                _cfg.MipBias = "auto-soft"; _cfg.FrameGenType = "mvfg"; _cfg.FrameGenX = "2"; _cfg.FpsCap = "60";
                _cfg.TextureQuality = "low"; _cfg.PoolSmall = "auto"; _cfg.OwnCardTexMb = "1024"; _cfg.TexPark = "1"; _cfg.TexParkPercent = "62";
                _cfg.Ambient = "0.6"; _cfg.AmbientAir = "0.55"; _cfg.ChromaScrub = true; _cfg.HeapHooks = true; _cfg.StreamRetire = true; _cfg.AskJoinCost = true; _cfg.TitlePriorityCap = true;
            }
            else if (preset == "quality")
            {
                _cfg.ConsoleProfile = "series-x"; _cfg.RenderRes = "720"; _cfg.DlssMode = "quality"; _cfg.DlssPreset = "m"; _cfg.V4DlssPreset = "M";
                _cfg.V4RayTracing = "full"; _cfg.V4StreamBudgetMb = "default"; _cfg.V4RtPositionsMb = "512"; _cfg.V4CpuBoost = "off_stock"; _cfg.Sharpen = "0.3";
                _cfg.MipBias = "auto-soft"; _cfg.FrameGenType = "mvfg"; _cfg.FrameGenX = "2"; _cfg.FpsCap = "60";
                _cfg.TextureQuality = "half"; _cfg.PoolSmall = "auto"; _cfg.OwnCardTexMb = "1536"; _cfg.TexPark = "1"; _cfg.TexParkPercent = "80";
                _cfg.Ambient = "0.8"; _cfg.AmbientAir = "0.7"; _cfg.ChromaScrub = true; _cfg.HeapHooks = true; _cfg.StreamRetire = true;
            }
            SyncControlsFromConfig();
            SaveAll();
            Toast("Preset applied & saved: " + preset);
        }

        private void MarkCustom()
        {
            if (_updatingUi) return;
            _cfg.Preset = "custom";
            HighlightPresetCards();
        }

        private void HighlightPresetCards()
        {
            if (_cardBalanced == null) return;
            _cardBalanced.BorderBrush = _cfg.Preset == "6gb_balanced" ? B("#FF2E93") : B("#2EFFFFFF");
            _cardUltra.BorderBrush = _cfg.Preset == "6gb_ultra" ? B("#C026D3") : B("#2EFFFFFF");
            _cardQuality.BorderBrush = _cfg.Preset == "quality" ? B("#FF2E93") : B("#2EFFFFFF");
        }

        private void SyncControlsFromConfig()
        {
            _updatingUi = true;
            _cbConsole.SelectedItem = _cfg.ConsoleProfile;
            _cbRes.SelectedItem = _cfg.RenderRes;
            _cbDlss.SelectedItem = _cfg.DlssMode;
            _cbDlssPreset.SelectedItem = _cfg.DlssPreset;
            _cbMipBias.SelectedItem = _cfg.MipBias;
            _cbFgType.SelectedItem = _cfg.FrameGenType;
            _cbFgX.SelectedItem = _cfg.FrameGenX;
            _cbFpsCap.SelectedItem = _cfg.FpsCap;
            double sharp;
            if (double.TryParse(_cfg.Sharpen, NumberStyles.Float, CultureInfo.InvariantCulture, out sharp))
                _slSharpen.Value = sharp;
            _lblSharpen.Text = _slSharpen.Value.ToString("0.00", CultureInfo.InvariantCulture);
            _chkHud.IsChecked = _cfg.ShowHudPanel;
            _chkFpsLine.IsChecked = _cfg.ShowFpsLine;

            _cbTexQuality.SelectedItem = _cfg.TextureQuality;
            _cbPoolSmall.SelectedItem = _cfg.PoolSmall;
            _cbOwnCardTex.SelectedItem = _cfg.OwnCardTexMb;
            _cbTexPark.SelectedItem = _cfg.TexPark;
            _cbTexParkPct.SelectedItem = _cfg.TexParkPercent;
            _chkStreamRetire.IsChecked = _cfg.StreamRetire;

            _cbAmbient.SelectedItem = _cfg.Ambient;
            _cbAmbientAir.SelectedItem = _cfg.AmbientAir;
            _cbShadowLift.SelectedItem = _cfg.ShadowLift;
            _chkChromaScrub.IsChecked = _cfg.ChromaScrub;
            _chkSpecular.IsChecked = _cfg.AmbientSpecular;
            _chkBvhMiss.IsChecked = _cfg.BvhMiss;
            _chkNanScrub.IsChecked = _cfg.NanScrub;

            _cbPageBufs.SelectedItem = _cfg.PageBuffers;
            if (_cbEngineCore != null) _cbEngineCore.SelectedItem = _cfg.EngineCore;
            if (_cbV4DisplayMode != null) _cbV4DisplayMode.SelectedItem = _cfg.V4DisplayMode;
            if (_cbV4RayTracing != null) _cbV4RayTracing.SelectedItem = _cfg.V4RayTracing;
            if (_cbV4Res != null) _cbV4Res.SelectedItem = _cfg.V4Resolution;
            if (_cbV4TexDetail != null) _cbV4TexDetail.SelectedItem = _cfg.V4TextureDetail;
            if (_cbV4CpuBoost != null) _cbV4CpuBoost.SelectedItem = _cfg.V4CpuBoost;
            if (_cbV4DlssPreset != null) _cbV4DlssPreset.SelectedItem = _cfg.V4DlssPreset;
            if (_cbV4CardBudget != null) _cbV4CardBudget.SelectedItem = _cfg.V4CardBudgetMb;
            if (_cbV4StreamBudget != null) _cbV4StreamBudget.SelectedItem = _cfg.V4StreamBudgetMb;
            if (_cbV4Workers != null) _cbV4Workers.SelectedItem = _cfg.V4SubrenderWorkers;
            if (_cbV4RtPos != null) _cbV4RtPos.SelectedItem = _cfg.V4RtPositionsMb;
            if (_chkAutoNvHeap != null) _chkAutoNvHeap.IsChecked = _cfg.AutoNvShaderHeap;
            _chkHeapHooks.IsChecked = _cfg.HeapHooks;
            _chkAskJoin.IsChecked = _cfg.AskJoinCost;
            _chkTitlePrio.IsChecked = _cfg.TitlePriorityCap;
            _chkHighPrio.IsChecked = _cfg.HighProcessPriority;
            _txtExtra.Text = _cfg.ExtraSwitches;
            if (_txtGameExe != null) _txtGameExe.Text = _cfg.GameExe;
            if (_txtDataDir != null) _txtDataDir.Text = _cfg.DataDir;
            if (_txtCacheDir != null) _txtCacheDir.Text = _cfg.CacheDir;
            if (_txtLogDir != null) _txtLogDir.Text = _cfg.LogDir;
            HighlightPresetCards();
            _updatingUi = false;
        }

        private void ReadControlsIntoConfig()
        {
            _cfg.ConsoleProfile = (_cbConsole.SelectedItem ?? "series-s").ToString();
            _cfg.RenderRes = (_cbRes.SelectedItem ?? "540").ToString();
            _cfg.DlssMode = (_cbDlss.SelectedItem ?? "performance").ToString();
            _cfg.DlssPreset = (_cbDlssPreset.SelectedItem ?? "k").ToString();
            _cfg.MipBias = (_cbMipBias.SelectedItem ?? "auto-soft").ToString();
            _cfg.FrameGenType = (_cbFgType.SelectedItem ?? "fsr").ToString();
            _cfg.FrameGenX = (_cbFgX.SelectedItem ?? "2").ToString();
            _cfg.FpsCap = (_cbFpsCap.SelectedItem ?? "60").ToString();
            _cfg.Sharpen = _slSharpen.Value.ToString("0.00", CultureInfo.InvariantCulture);
            _cfg.ShowHudPanel = _chkHud.IsChecked == true;
            _cfg.ShowFpsLine = _chkFpsLine.IsChecked == true;

            _cfg.TextureQuality = (_cbTexQuality.SelectedItem ?? "half").ToString();
            _cfg.PoolSmall = (_cbPoolSmall.SelectedItem ?? "auto").ToString();
            _cfg.OwnCardTexMb = (_cbOwnCardTex.SelectedItem ?? "1280").ToString();
            _cfg.TexPark = (_cbTexPark.SelectedItem ?? "1").ToString();
            _cfg.TexParkPercent = (_cbTexParkPct.SelectedItem ?? "72").ToString();
            _cfg.StreamRetire = _chkStreamRetire.IsChecked == true;

            _cfg.Ambient = (_cbAmbient.SelectedItem ?? "0.8").ToString();
            _cfg.AmbientAir = (_cbAmbientAir.SelectedItem ?? "0.7").ToString();
            _cfg.ShadowLift = (_cbShadowLift.SelectedItem ?? "0").ToString();
            _cfg.ChromaScrub = _chkChromaScrub.IsChecked == true;
            _cfg.AmbientSpecular = _chkSpecular.IsChecked == true;
            _cfg.BvhMiss = _chkBvhMiss.IsChecked == true;
            _cfg.NanScrub = _chkNanScrub.IsChecked == true;

            _cfg.PageBuffers = (_cbPageBufs.SelectedItem ?? "3").ToString();
            if (_cbEngineCore != null) _cfg.EngineCore = (_cbEngineCore.SelectedItem ?? "v4_cnf").ToString();
            if (_cbV4DisplayMode != null) _cfg.V4DisplayMode = (_cbV4DisplayMode.SelectedItem ?? "fullscreen").ToString();
            if (_cbV4RayTracing != null) _cfg.V4RayTracing = (_cbV4RayTracing.SelectedItem ?? "full").ToString();
            if (_cbV4Res != null) _cfg.V4Resolution = (_cbV4Res.SelectedItem ?? "1920x1080").ToString();
            if (_cbV4TexDetail != null) _cfg.V4TextureDetail = (_cbV4TexDetail.SelectedItem ?? "full").ToString();
            if (_cbV4CpuBoost != null) _cfg.V4CpuBoost = (_cbV4CpuBoost.SelectedItem ?? "balanced_console").ToString();
            if (_cbV4DlssPreset != null) _cfg.V4DlssPreset = (_cbV4DlssPreset.SelectedItem ?? "M").ToString();
            if (_cbV4CardBudget != null) _cfg.V4CardBudgetMb = (_cbV4CardBudget.SelectedItem ?? "default").ToString();
            if (_cbV4StreamBudget != null) _cfg.V4StreamBudgetMb = (_cbV4StreamBudget.SelectedItem ?? "2150").ToString();
            if (_cbV4Workers != null) _cfg.V4SubrenderWorkers = (_cbV4Workers.SelectedItem ?? "8").ToString();
            if (_cbV4RtPos != null) _cfg.V4RtPositionsMb = (_cbV4RtPos.SelectedItem ?? "256").ToString();
            if (_chkAutoNvHeap != null) _cfg.AutoNvShaderHeap = _chkAutoNvHeap.IsChecked == true;
            _cfg.HeapHooks = _chkHeapHooks.IsChecked == true;
            _cfg.AskJoinCost = _chkAskJoin.IsChecked == true;
            _cfg.TitlePriorityCap = _chkTitlePrio.IsChecked == true;
            _cfg.HighProcessPriority = _chkHighPrio.IsChecked == true;
            _cfg.ExtraSwitches = _txtExtra.Text.Trim();
            if (_txtGameExe != null) _cfg.GameExe = _txtGameExe.Text.Trim();
            if (_txtDataDir != null && !string.IsNullOrWhiteSpace(_txtDataDir.Text)) _cfg.DataDir = _txtDataDir.Text.Trim();
            if (_txtCacheDir != null && !string.IsNullOrWhiteSpace(_txtCacheDir.Text)) _cfg.CacheDir = _txtCacheDir.Text.Trim();
            if (_txtLogDir != null && !string.IsNullOrWhiteSpace(_txtLogDir.Text)) _cfg.LogDir = _txtLogDir.Text.Trim();
        }

        private void SaveAll()
        {
            ReadControlsIntoConfig();
            _cfg.Save(_configPath);
            WriteMenuSettingsFile();
        }

        private void WriteMenuSettingsFile()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Managed by Shadder Launcher; live F1 overlay edits are preserved.");
            sb.AppendLine("DARNER_MENU_SETTINGS_VERSION=2");
            if (!string.IsNullOrWhiteSpace(HardwareInfo.Current.GpuFullName))
                sb.AppendLine("DARNER_ADAPTER=" + HardwareInfo.Current.GpuFullName);
            sb.AppendLine("DARNER_MENU_CONSOLE=" + _cfg.ConsoleProfile);
            sb.AppendLine("DARNER_MENU_S_RES=" + _cfg.RenderRes);
            sb.AppendLine("DARNER_MENU_DLSS=" + _cfg.DlssMode);
            sb.AppendLine("DARNER_DLSS_PRESET=" + (_cfg.DlssPreset == "default" ? "" : _cfg.DlssPreset));
            sb.AppendLine("DARNER_MIP_BIAS=" + _cfg.MipBias);
            sb.AppendLine("DARNER_MENU_FG_TYPE=" + (_cfg.FrameGenType == "off" ? "fsr" : _cfg.FrameGenType));
            sb.AppendLine("DARNER_MENU_FRAMEGEN=" + (_cfg.FrameGenType == "off" ? "0" : _cfg.FrameGenX));
            sb.AppendLine("DARNER_MENU_FPS=" + _cfg.FpsCap);
            sb.AppendLine("DARNER_SHARPEN=" + _cfg.Sharpen);
            sb.AppendLine("DARNER_PANEL=" + (_cfg.ShowHudPanel ? "1" : "0"));
            sb.AppendLine("DARNER_FPS_LINE=" + (_cfg.ShowFpsLine ? "1" : "0"));
            sb.AppendLine("DARNER_TEXTURE_QUALITY=" + _cfg.TextureQuality);
            sb.AppendLine("DARNER_AMBIENT=" + _cfg.Ambient);
            sb.AppendLine("DARNER_AMBIENT_AIR=" + _cfg.AmbientAir);
            sb.AppendLine("DARNER_AMBIENT_SPECULAR=" + (_cfg.AmbientSpecular ? "1" : ""));
            sb.AppendLine("DARNER_SHADOW_LIFT=" + _cfg.ShadowLift);
            sb.AppendLine("DARNER_IME_ENGLISH=1");
            File.WriteAllText(_menuSettingsPath, sb.ToString(), Encoding.UTF8);
        }

        private bool EnsureNvidiaShaderHeap(bool forceNotify)
        {
            if (!File.Exists(_enginePath)) return false;
            try
            {
                var chk = new ProcessStartInfo
                {
                    FileName = _enginePath,
                    Arguments = "nv-profile --status --exe shadder-v4-engine.exe --exe game_scarlett_master.exe",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                string statusOut = "";
                using (var p = Process.Start(chk))
                {
                    if (p != null)
                    {
                        statusOut = p.StandardOutput.ReadToEnd() + "\n" + p.StandardError.ReadToEnd();
                        p.WaitForExit(5000);
                    }
                }
                bool v4Ready = false;
                bool gameReady = false;
                foreach (var raw in statusOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var line = raw.ToLowerInvariant();
                    bool has1g = line.Contains("1024 mib") || line.Contains("2048 mib");
                    if (line.StartsWith("shadder-v4-engine.exe") && has1g) v4Ready = true;
                    if (line.StartsWith("game_scarlett_master.exe") && has1g) gameReady = true;
                }
                if (v4Ready && gameReady)
                {
                    if (forceNotify) Toast("NVIDIA 1 GB Shader Heap (0x001ABC0F) is already active!");
                    return true;
                }

                // Auto-apply via single UAC elevation (zero NVIDIA Profile Inspector needed)
                var apply = new ProcessStartInfo
                {
                    FileName = _enginePath,
                    Arguments = "nv-profile --mb 1024 --exe shadder-v4-engine.exe --exe game_scarlett_master.exe",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var elev = Process.Start(apply))
                {
                    if (elev != null) elev.WaitForExit(15000);
                }
                Toast("Applied NVIDIA 1 GB Shader Heap (0x001ABC0F = 0x40000000)!");
                return true;
            }
            catch
            {
                if (forceNotify) Toast("Skipped NVIDIA Shader Heap UAC prompt (you can apply it anytime in Tools).");
                return false;
            }
        }

        private void SyncResolutionFromV4SettingsIni()
        {
            try
            {
                string iniPath = System.IO.Path.Combine(_cfg.DataDir, "7952987A", "settings.ini");
                if (!File.Exists(iniPath)) return;
                bool inPicture = false;
                foreach (var raw in File.ReadAllLines(iniPath))
                {
                    string t = raw.Trim();
                    if (t.StartsWith("[") && t.EndsWith("]"))
                    {
                        inPicture = t.Equals("[picture]", StringComparison.OrdinalIgnoreCase);
                        continue;
                    }
                    if (!inPicture || t.StartsWith(";") || t.StartsWith("#")) continue;
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    if (k.Equals("resolution", StringComparison.OrdinalIgnoreCase))
                    {
                        string v = raw.Substring(eq + 1).Trim();
                        if (!string.IsNullOrWhiteSpace(v))
                            _cfg.V4Resolution = v;
                        break;
                    }
                }
            }
            catch { }
        }

        private static bool TryParseResolution(string res, out int w, out int h)
        {
            w = 0; h = 0;
            if (string.IsNullOrWhiteSpace(res)) return false;
            int x = res.IndexOf('x');
            if (x < 0) x = res.IndexOf('X');
            if (x <= 0 || x >= res.Length - 1) return false;
            return int.TryParse(res.Substring(0, x).Trim(), out w)
                && int.TryParse(res.Substring(x + 1).Trim(), out h)
                && w > 0 && h > 0;
        }

        private void SyncV4SettingsIni()
        {
            try
            {
                string titleDir = System.IO.Path.Combine(_cfg.DataDir, "7952987A");
                Directory.CreateDirectory(titleDir);
                string iniPath = System.IO.Path.Combine(titleDir, "settings.ini");

                string upscalerMode = "performance";
                if (_cfg.DlssMode == "ultraperformance") upscalerMode = "ultra performance";
                else if (_cfg.DlssMode == "balanced") upscalerMode = "balanced";
                else if (_cfg.DlssMode == "quality") upscalerMode = "quality";

                // Detect GPU vendor & installed upscaler DLLs so AMD/Intel GPUs and fresh installs
                // without Install-Upscalers.cmd NEVER write an impossible DLSS+FG settings combo.
                var hw = HardwareInfo.Current;
                bool isNvidia = hw.GpuFullName != null && (hw.GpuFullName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || hw.GpuFullName.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 || hw.GpuFullName.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0);
                string v4Dir = System.IO.Path.Combine(_rootDir, "engine-v4");
                bool hasDlss = File.Exists(System.IO.Path.Combine(v4Dir, "dlss", "nvngx_dlss.dll"));
                bool hasFsr = File.Exists(System.IO.Path.Combine(v4Dir, "fsr", "amd_fidelityfx_loader_dx12.dll"));
                bool hasStreamline = File.Exists(System.IO.Path.Combine(v4Dir, "streamline", "sl.interposer.dll"))
                    || (!string.IsNullOrWhiteSpace(_cfg.StreamlineDir) && File.Exists(System.IO.Path.Combine(_cfg.StreamlineDir, "sl.interposer.dll")));

                string upscalerVal = "off";
                if (isNvidia && hasDlss) upscalerVal = "dlss";
                else if (hasFsr) upscalerVal = "fsr";
                else if (isNvidia) upscalerVal = "off";

                string fgMode = "off";
                if (_cfg.FrameGenType != "off" && _cfg.FrameGenX != "0" && upscalerVal != "off")
                {
                    if (_cfg.FrameGenX == "3") fgMode = "3x";
                    else if (_cfg.FrameGenX == "4") fgMode = "4x";
                    else fgMode = "2x";
                }
                string fgGen = "mvfg";
                if (_cfg.FrameGenType == "dlss" && isNvidia && hasStreamline) fgGen = "dlss";
                else if (_cfg.FrameGenType == "fsr" && hasFsr) fgGen = "fsr";
                else fgGen = "mvfg";
                string fps = (_cfg.FpsCap == "30" || _cfg.FpsCap == "40" || _cfg.FpsCap == "60") ? _cfg.FpsCap : "60";

                // Snap sharpening to valid engine enum choices: off, 0.1..0.9, 1
                string sharpVal = "0.2";
                double sParsed;
                if (double.TryParse(_cfg.Sharpen, NumberStyles.Float, CultureInfo.InvariantCulture, out sParsed))
                {
                    int tenths = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, sParsed)) * 10.0);
                    if (tenths <= 0) sharpVal = "off";
                    else if (tenths >= 10) sharpVal = "1";
                    else sharpVal = (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture);
                }
                string resVal = string.IsNullOrWhiteSpace(_cfg.V4Resolution) ? "default" : _cfg.V4Resolution.Trim();
                var desired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "resolution", resVal },
                    { "frame_rate", fps },
                    { "upscaler", upscalerVal },
                    { "upscaler_mode", upscalerMode },
                    { "upscaler_sharpening", sharpVal },
                    { "frame_generation", fgMode },
                    { "frame_generator", fgGen },
                    { "reflex", isNvidia ? "boost" : "default" },
                    { "texture_detail", string.IsNullOrWhiteSpace(_cfg.V4TextureDetail) ? "full" : _cfg.V4TextureDetail },
                    { "motion_blur", "off" }
                };

                var untested = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string boost = string.IsNullOrWhiteSpace(_cfg.V4CpuBoost) ? "balanced_console" : _cfg.V4CpuBoost;
                if (boost == "balanced_console")
                {
                    untested["bvh_quality"] = "low";
                    untested["rt_lod_light_shadows"] = "default";
                    untested["rt_dynamic_shadows"] = "default";
                    untested["lod_scale"] = "default";
                    untested["grass_lod"] = "0.75";
                    untested["tex_lod_scale_global"] = "1";
                    untested["small_cull_threshold"] = "1";
                    // Keep world texture streaming at default so buildings, roads, and trees stay 100% sharp & loaded
                    untested["texture_streaming_quality"] = "default";
                    untested["ped_max_texture_quality"] = "high";
                    untested["ped_prop_max_texture_quality"] = "high";
                    untested["max_tex_upgrades_per_frame"] = "default";
                    untested["shadow_soft_shadows"] = "default";
                    untested["shadow_grass_shadows"] = "low";
                    untested["shadow_particle_shadows"] = "off";
                    untested["vehicle_hd_count"] = "default";
                    untested["tree_tessellation_enabled"] = "off";
                    untested["water_tessellation_quality"] = "low";
                    untested["hair_gpu_memory_budget"] = "low";
                    untested["map_msaa"] = "off";
                    untested["ssro_sample_count"] = "default";
                }
                else if (boost == "max_fps")
                {
                    untested["bvh_quality"] = "low";
                    untested["rt_lod_light_shadows"] = "default";
                    untested["rt_dynamic_shadows"] = "default";
                    untested["lod_scale"] = "0.75";
                    untested["grass_lod"] = "0.5";
                    untested["tex_lod_scale_global"] = "1";
                    untested["small_cull_threshold"] = "2";
                    untested["texture_streaming_quality"] = "medium";
                    untested["max_tex_upgrades_per_frame"] = "default";
                    untested["shadow_soft_shadows"] = "low";
                    untested["shadow_grass_shadows"] = "low";
                    untested["shadow_particle_shadows"] = "off";
                    untested["vehicle_hd_count"] = "default";
                    untested["tree_tessellation_enabled"] = "off";
                    untested["water_tessellation_quality"] = "low";
                    untested["hair_gpu_memory_budget"] = "default";
                    untested["map_msaa"] = "off";
                    untested["ssro_sample_count"] = "2";
                }
                else
                {
                    string[] resetKeys = new[] {
                        "bvh_quality", "rt_lod_light_shadows", "rt_dynamic_shadows", "lod_scale",
                        "grass_lod", "tex_lod_scale_global", "small_cull_threshold", "texture_streaming_quality",
                        "ped_max_texture_quality", "ped_prop_max_texture_quality",
                        "max_tex_upgrades_per_frame", "shadow_soft_shadows",
                        "shadow_grass_shadows", "shadow_particle_shadows", "vehicle_hd_count",
                        "tree_tessellation_enabled", "water_tessellation_quality", "hair_gpu_memory_budget",
                        "map_msaa", "ssro_sample_count"
                    };
                    foreach (var rk in resetKeys) untested[rk] = "default";
                }

                var utf8NoBom = new UTF8Encoding(false);
                if (!File.Exists(iniPath))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("; Shadder v4.2 Auto-Configured CNF Settings");
                    sb.AppendLine("[picture]");
                    foreach (var kv in desired) sb.AppendLine(kv.Key + " = " + kv.Value);
                    sb.AppendLine();
                    sb.AppendLine("[untested]");
                    foreach (var kv in untested) sb.AppendLine(kv.Key + " = " + kv.Value);
                    File.WriteAllText(iniPath, sb.ToString(), utf8NoBom);
                    return;
                }

                var lines = File.ReadAllLines(iniPath);
                string section = "";
                var seenPic = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seenUnt = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var output = new List<string>(lines.Length + desired.Count + untested.Count);
                for (int i = 0; i < lines.Length; i++)
                {
                    string raw = lines[i];
                    string t = raw.Trim();
                    if (t.StartsWith("[") && t.EndsWith("]"))
                    {
                        if (section == "picture")
                        {
                            foreach (var kv in desired)
                                if (!seenPic.Contains(kv.Key)) output.Add(kv.Key + " = " + kv.Value);
                        }
                        else if (section == "untested")
                        {
                            foreach (var kv in untested)
                                if (!seenUnt.Contains(kv.Key)) output.Add(kv.Key + " = " + kv.Value);
                        }
                        section = t.Substring(1, t.Length - 2).Trim().ToLowerInvariant();
                        output.Add(raw);
                        continue;
                    }
                    if ((section == "picture" || section == "untested") && !t.StartsWith(";") && !t.StartsWith("#"))
                    {
                        int eq = raw.IndexOf('=');
                        if (eq > 0)
                        {
                            string key = raw.Substring(0, eq).Trim();
                            string val;
                            if (section == "picture" && desired.TryGetValue(key, out val))
                            {
                                seenPic.Add(key);
                                output.Add(key + " = " + val);
                                continue;
                            }
                            if (section == "untested" && untested.TryGetValue(key, out val))
                            {
                                seenUnt.Add(key);
                                output.Add(key + " = " + val);
                                continue;
                            }
                        }
                    }
                    output.Add(raw);
                }
                if (section == "picture")
                {
                    foreach (var kv in desired)
                        if (!seenPic.Contains(kv.Key)) output.Add(kv.Key + " = " + kv.Value);
                }
                else if (section == "untested")
                {
                    foreach (var kv in untested)
                        if (!seenUnt.Contains(kv.Key)) output.Add(kv.Key + " = " + kv.Value);
                }
                File.WriteAllLines(iniPath, output.ToArray(), utf8NoBom);
            }
            catch { }
        }

        private void EnsureHighPerformanceGpuPreference(string v4Exe, string gameExe)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (key == null) return;
                    if (!string.IsNullOrWhiteSpace(v4Exe) && File.Exists(v4Exe))
                        key.SetValue(v4Exe, "GpuPreference=2;", RegistryValueKind.String);
                    if (!string.IsNullOrWhiteSpace(gameExe) && File.Exists(gameExe))
                        key.SetValue(gameExe, "GpuPreference=2;", RegistryValueKind.String);
                }
            }
            catch { }
        }

        private void InstallMfgUnlockerAsync(Button btn)
        {
            string v4Dir = System.IO.Path.Combine(_rootDir, "engine-v4");
            string v4Exe = System.IO.Path.Combine(v4Dir, "shadder-v4-engine.exe");
            if (!File.Exists(v4Exe))
            {
                MessageBox.Show("Missing engine-v4\\shadder-v4-engine.exe.", "SHADDER v9.0", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (Process.GetProcessesByName("shadder-v4-engine").Length > 0)
            {
                MessageBox.Show("Please close the running game before installing or updating MFG Unlocker.", "SHADDER v9.0", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var confirm = MessageBox.Show(
                "Download the latest MFG Unlocker from github.com/dashdogy/MFG-Unlocker (MIT third-party mod, not part of SHADDER),\n" +
                "verify both ZIP and DLL SHA-256 checksums, and install it to engine-v4\\mfg\\winmm.dll?\n\n" +
                "Also make sure NVIDIA Streamline is installed (run Install-Upscalers.cmd -> Streamline) for DLSS Frame Generation on RTX 20/30 GPUs.",
                "Install MFG Unlocker (RTX 20/30)", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            btn.IsEnabled = false;
            btn.Content = "Downloading & Verifying...";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                string ver = "";
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "SHADDER-v9.0";
                        string sumsText = wc.DownloadString("https://github.com/dashdogy/MFG-Unlocker/releases/latest/download/SHA256SUMS.txt");
                        string zipName = null, zipSha = null, dllSha = null;
                        foreach (var raw in sumsText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var parts = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length < 2) continue;
                            string h = parts[0].Trim().ToLowerInvariant();
                            string n = parts[parts.Length - 1].Trim().TrimStart('*');
                            if (h.Length != 64) continue;
                            if (n.StartsWith("MFGUnlocker-", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            {
                                zipName = n; zipSha = h;
                            }
                            else if (string.Equals(n, "MFGUnlocker.dll", StringComparison.OrdinalIgnoreCase))
                            {
                                dllSha = h;
                            }
                        }
                        if (string.IsNullOrEmpty(zipName) || string.IsNullOrEmpty(zipSha) || string.IsNullOrEmpty(dllSha))
                            throw new InvalidDataException("SHA256SUMS.txt did not contain expected MFGUnlocker entries.");

                        ver = zipName.Substring("MFGUnlocker-".Length);
                        if (ver.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) ver = ver.Substring(0, ver.Length - 4);

                        byte[] zipBytes = wc.DownloadData("https://github.com/dashdogy/MFG-Unlocker/releases/latest/download/" + zipName);
                        using (var sha = SHA256.Create())
                        {
                            string gotZip = BitConverter.ToString(sha.ComputeHash(zipBytes)).Replace("-", "").ToLowerInvariant();
                            if (gotZip != zipSha) throw new InvalidDataException(zipName + " failed SHA-256 verification.");
                        }

                        byte[] dllBytes = null;
                        using (var ms = new MemoryStream(zipBytes))
                        using (var za = new ZipArchive(ms, ZipArchiveMode.Read))
                        {
                            var entry = za.Entries.FirstOrDefault(e => string.Equals(e.Name, "MFGUnlocker.dll", StringComparison.OrdinalIgnoreCase));
                            if (entry == null) throw new InvalidDataException(zipName + " did not contain MFGUnlocker.dll.");
                            using (var es = entry.Open())
                            using (var outMs = new MemoryStream())
                            {
                                es.CopyTo(outMs);
                                dllBytes = outMs.ToArray();
                            }
                        }
                        using (var sha = SHA256.Create())
                        {
                            string gotDll = BitConverter.ToString(sha.ComputeHash(dllBytes)).Replace("-", "").ToLowerInvariant();
                            if (gotDll != dllSha) throw new InvalidDataException("MFGUnlocker.dll failed SHA-256 verification.");
                        }

                        string mfgDir = System.IO.Path.Combine(v4Dir, "mfg");
                        Directory.CreateDirectory(mfgDir);
                        string dstDll = System.IO.Path.Combine(mfgDir, "winmm.dll");
                        string tmpDll = dstDll + ".download";
                        File.WriteAllBytes(tmpDll, dllBytes);
                        if (File.Exists(dstDll)) File.Replace(tmpDll, dstDll, null);
                        else File.Move(tmpDll, dstDll);
                        File.WriteAllText(System.IO.Path.Combine(mfgDir, "MFGUnlocker-version.txt"), ver + "\r\n", Encoding.UTF8);
                    }
                }
                catch (Exception ex) { err = ex.Message; }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    btn.IsEnabled = true;
                    btn.Content = "Install / Update MFG Unlocker (RTX 20/30)";
                    if (err != null)
                    {
                        MessageBox.Show("MFG Unlocker install failed:\n" + err, "SHADDER v9.0", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                    _cfg.FrameGenType = "dlss";
                    if (_cbFgType != null) _cbFgType.SelectedItem = "dlss";
                    SaveAll();
                    bool hasSl = File.Exists(System.IO.Path.Combine(v4Dir, "streamline", "sl.interposer.dll"))
                        || (!string.IsNullOrWhiteSpace(_cfg.StreamlineDir) && File.Exists(System.IO.Path.Combine(_cfg.StreamlineDir, "sl.interposer.dll")));
                    string slNote = hasSl
                        ? "NVIDIA Streamline detected! Click PLAY and press Backspace in-game for the MFG Unlocker menu."
                        : "Next step: run Install-Upscalers.cmd and accept NVIDIA Streamline so DLSS Frame Generation activates, then click PLAY (Backspace opens its menu).";
                    MessageBox.Show("MFG Unlocker " + ver + " verified & installed to engine-v4\\mfg\\winmm.dll!\nFrame Generation switched to dlss.\n\n" + slNote,
                        "MFG Unlocker Ready", MessageBoxButton.OK, MessageBoxImage.Information);
                    Toast("MFG Unlocker " + ver + " installed & verified!");
                }));
            });
        }

        private void LaunchGameV4()
        {
            if (IsRunningFromTempArchive())
            {
                MessageBox.Show(
                    "Please extract the ENTIRE SHADDER-v9.0-Windows.zip to a normal folder (for example C:\\SHADDER or D:\\SHADDER) before clicking PLAY.",
                    "SHADDER v9.0 — Extract ZIP First", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            string v4Dir = System.IO.Path.Combine(_rootDir, "engine-v4");
            string v4Exe = System.IO.Path.Combine(v4Dir, "shadder-v4-engine.exe");
            if (!File.Exists(v4Exe))
            {
                MessageBox.Show(
                    "Missing SHADDER v9.0 engine binary:\n" + v4Exe + "\n\n" +
                    "Please re-extract the full SHADDER-v9.0-Windows.zip and check Windows Defender Protection History if it quarantined engine-v4\\shadder-v4-engine.exe.",
                    "SHADDER v9.0 — Missing Engine", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            string shaderReplaceDir = System.IO.Path.Combine(v4Dir, "shader-replace");
            if (!Directory.Exists(shaderReplaceDir) || Directory.GetFiles(shaderReplaceDir, "*.dxil").Length == 0)
            {
                MessageBox.Show(
                    "Missing required shader replacements folder:\n" + shaderReplaceDir + "\n\n" +
                    "Please re-extract the full SHADDER v9.0 ZIP (including engine-v4\\shader-replace\\) so the game can launch.",
                    "SHADDER v9.0 — Missing Files", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (string.IsNullOrWhiteSpace(_cfg.GameExe) || !File.Exists(_cfg.GameExe))
            {
                var pick = MessageBox.Show(
                    "Please select your game_scarlett_master.exe first!\n\nClick OK to browse for game_scarlett_master.exe now.",
                    "SHADDER v9.0 — Select Game Executable", MessageBoxButton.OKCancel, MessageBoxImage.Information);
                if (pick == MessageBoxResult.OK)
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog
                    {
                        Title = "Select game_scarlett_master.exe",
                        Filter = "GTA VI Executable (game_scarlett_master.exe)|game_scarlett_master.exe|All Executables (*.exe)|*.exe"
                    };
                    if (dlg.ShowDialog() == true && File.Exists(dlg.FileName))
                    {
                        _cfg.GameExe = dlg.FileName;
                        SyncControlsFromConfig();
                        SaveAll();
                    }
                    else return;
                }
                else return;
            }

            // Friendly one-click offer to run Install-Upscalers.cmd on brand-new installs
            bool hasDlssDll = File.Exists(System.IO.Path.Combine(v4Dir, "dlss", "nvngx_dlss.dll"));
            bool hasFsrDll = File.Exists(System.IO.Path.Combine(v4Dir, "fsr", "amd_fidelityfx_loader_dx12.dll"));
            string upscalerCmd = System.IO.Path.Combine(_rootDir, "Install-Upscalers.cmd");
            if (!hasDlssDll && !hasFsrDll && File.Exists(upscalerCmd))
            {
                var ans = MessageBox.Show(
                    "Official NVIDIA DLSS / AMD FSR / Streamline DLLs are not installed yet!\n\n" +
                    "Click YES to run Install-Upscalers.cmd now (recommended, takes ~30 seconds, downloads official verified DLLs from NVIDIA & AMD).\n" +
                    "Click NO to launch immediately using the game's built-in upscaler.",
                    "SHADDER v9.0 — Install Official Upscalers?", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (ans == MessageBoxResult.Cancel) return;
                if (ans == MessageBoxResult.Yes)
                {
                    try { Process.Start(new ProcessStartInfo { FileName = upscalerCmd, WorkingDirectory = _rootDir, UseShellExecute = true }); }
                    catch (Exception ex) { MessageBox.Show("Could not launch Install-Upscalers.cmd:\n" + ex.Message, "SHADDER v9.0", MessageBoxButton.OK, MessageBoxImage.Error); }
                    return;
                }
            }

            // Pin discrete high-performance GPU in Windows DirectX preferences (prevents Optimus iGPU crashes)
            EnsureHighPerformanceGpuPreference(v4Exe, _cfg.GameExe);

            if (_cfg.AutoNvShaderHeap)
            {
                EnsureNvidiaShaderHeap(false);
            }

            string v4Cache = System.IO.Path.Combine(_rootDir, "cache-v4");
            Directory.CreateDirectory(v4Cache);
            Directory.CreateDirectory(_cfg.DataDir);
            Directory.CreateDirectory(_cfg.LogDir);

            bool isFirstLaunch = !File.Exists(System.IO.Path.Combine(v4Cache, "created-pipelines.bin"));
            SyncV4SettingsIni();

            var args = new StringBuilder();
            args.Append("run \"").Append(_cfg.GameExe).Append("\" --execute");
            args.Append(" --console ").Append(_cfg.ConsoleProfile == "series-x" ? "series-x" : "series-s");
            if (!string.IsNullOrWhiteSpace(_cfg.V4StreamBudgetMb) && _cfg.V4StreamBudgetMb != "default")
                args.Append(" --stream-budget ").Append(_cfg.V4StreamBudgetMb);
            if (!string.IsNullOrWhiteSpace(_cfg.V4CardBudgetMb) && _cfg.V4CardBudgetMb != "default")
                args.Append(" --card-budget ").Append(_cfg.V4CardBudgetMb);
            args.Append(" -- -skipToIIS");

            try
            {
                // Timestamped non-overwriting log file (prunes beyond newest 20 runs)
                string logPath = System.IO.Path.Combine(_cfg.LogDir, "shadder-v9.0-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                try
                {
                    var oldLogs = new DirectoryInfo(_cfg.LogDir).GetFiles("shadder-*.log")
                        .OrderByDescending(f => f.LastWriteTimeUtc).Skip(19).ToList();
                    foreach (var old in oldLogs) { try { old.Delete(); } catch { } }
                }
                catch { }
                var psi = new ProcessStartInfo
                {
                    FileName = v4Exe,
                    Arguments = args.ToString(),
                    WorkingDirectory = v4Dir,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                // Env-var hygiene: scrub any stale inherited LARP_* vars so settings.ini stays authoritative
                var staleLarp = new List<string>();
                foreach (System.Collections.DictionaryEntry de in psi.EnvironmentVariables)
                {
                    string k = de.Key != null ? de.Key.ToString() : "";
                    if (k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase))
                        staleLarp.Add(k);
                }
                foreach (var k in staleLarp) psi.EnvironmentVariables.Remove(k);

                var hw = HardwareInfo.Current;
                bool veryLowVramGpu = hw.VramGb > 0 && hw.VramGb <= 6;
                bool lowVramGpu = hw.VramGb > 0 && hw.VramGb <= 8;
                bool lowRamPc = hw.RamGb > 0 && hw.RamGb <= 16;
                bool veryLowRamPc = hw.RamGb > 0 && hw.RamGb <= 8;
                bool isNvidia = hw.GpuFullName != null && (hw.GpuFullName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || hw.GpuFullName.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 || hw.GpuFullName.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0);

                psi.EnvironmentVariables["LARP_CACHE_DIR"] = v4Cache;
                psi.EnvironmentVariables["LARP_DATA_DIR"] = _cfg.DataDir;
                // Do NOT set LARP_RESOLUTION env var here: resolution is written to settings.ini
                // so the in-game F10 -> Picture -> Resolution setting stays unlocked and editable!
                if (isNvidia)
                    psi.EnvironmentVariables["LARP_D3D12_ADAPTER"] = "NVIDIA";
                psi.EnvironmentVariables["LARP_DLSS_PATH"] = System.IO.Path.Combine(v4Dir, "dlss");
                psi.EnvironmentVariables["LARP_FSR_PATH"] = System.IO.Path.Combine(v4Dir, "fsr");
                psi.EnvironmentVariables["LARP_DLSS_PRESET"] = string.IsNullOrWhiteSpace(_cfg.V4DlssPreset) ? "M" : _cfg.V4DlssPreset;
                // Run CAS in linear HDR so upgraded ChromaScrub + dark single-channel fringe guard + hue-locked
                // luminance sharpening eliminates DLSS red/green night & water outlines with zero NIS blue shift.
                psi.EnvironmentVariables["LARP_SHARPEN_MODE"] = "cas";
                psi.EnvironmentVariables["LARP_LUMASHARPEN"] = "0";
                psi.EnvironmentVariables["LARP_RAY_TRACING"] = string.IsNullOrWhiteSpace(_cfg.V4RayTracing) ? (lowVramGpu ? "reduced" : "full") : _cfg.V4RayTracing;
                psi.EnvironmentVariables["LARP_EVEN_PACING"] = "1";
                psi.EnvironmentVariables["LARP_MEMORY_SAVER"] = "1";
                // Scoped buffer-copy barriers, batched legacy transitions & BindFast (larp-dilih 1.2.4.2):
                // zero visual change, higher native FPS & lower CPU lock overhead
                psi.EnvironmentVariables["LARP_SCOPED_COPY_BARRIER"] = "1";
                psi.EnvironmentVariables["LARP_BATCH_TRANSITIONS"] = "1";
                psi.EnvironmentVariables["LARP_BIND_FAST"] = "1";
                // DirectStorage oldest-batch-first scheduling + faster streaming throughput (fixes late road/world textures while driving)
                psi.EnvironmentVariables["LARP_DSTORAGE_ORDER"] = "oldest";
                if (!veryLowRamPc)
                {
                    psi.EnvironmentVariables["LARP_DSTORAGE_STAGING_MB"] = "48";
                    if (lowRamPc && Environment.ProcessorCount >= 8)
                        psi.EnvironmentVariables["LARP_DSTORAGE_WORKERS"] = "6";
                }
                // Cap non-lasting runtime graphics PSO wait to 16 ms (avoids long hitches without causing skipped-draw flickers)
                psi.EnvironmentVariables["LARP_PIPELINE_WAIT_MS"] = "16";
                // Keep 64 MB of committed write-combined RAM pages (0 VRAM cost) — cuts VirtualAlloc/Free long-frame stutters ~4x
                psi.EnvironmentVariables["LARP_WC_KEEP"] = veryLowRamPc ? "0" : "1";
                psi.EnvironmentVariables["LARP_WC_KEEP_MB"] = "64";
                // Heap-ahead ON (heaps.rs keeps system-RAM Upload heaps pre-stocked & keeps 1 spare Card heap under target)
                psi.EnvironmentVariables["LARP_HEAP_AHEAD"] = "1";
                // Keep WDDM residency priorities OFF on <=8 GB GPUs so we never fight NVIDIA Streamline DLSS-FG buffers
                psi.EnvironmentVariables["LARP_RESIDENCY_PRIORITY"] = lowVramGpu ? "0" : "1";
                psi.EnvironmentVariables["LARP_WATER_CLEAR"] = "0";
                // Deep XMA + WASAPI audio cushion eliminates crackling & ring underruns during heavy streaming
                psi.EnvironmentVariables["LARP_AUDIO_BUFFER_MS"] = "160";
                psi.EnvironmentVariables["LARP_XMA_HOLD_MS"] = "120";
                psi.EnvironmentVariables["LARP_AUDIO_DEVICE_MS"] = "80";
                psi.EnvironmentVariables["LARP_SUBRENDER_WORKERS"] = _cfg.V4SubrenderWorkers;
                psi.EnvironmentVariables["LARP_RT_POSITIONS_MB"] = _cfg.V4RtPositionsMb;
                // PREFER_FAST_BUILD on <=8 GB GPUs keeps RT BVH VRAM ~150 MB smaller
                psi.EnvironmentVariables["LARP_RT_FAST_TRACE"] = lowVramGpu ? "0" : "1";
                bool wantFs = !string.Equals(_cfg.V4DisplayMode, "windowed", StringComparison.OrdinalIgnoreCase);
                psi.EnvironmentVariables["LARP_FULLSCREEN"] = wantFs ? "1" : "0";
                psi.EnvironmentVariables["LARP_DISPLAY_MODE"] = wantFs ? "borderless" : "windowed";
                // Always fill edge-to-edge in fullscreen so zero black bars appear top or bottom
                psi.EnvironmentVariables["LARP_STRETCH"] = wantFs ? "1" : "0";
                psi.EnvironmentVariables["LARP_WARM"] = "used";
                if (lowVramGpu)
                {
                    psi.EnvironmentVariables["LARP_LOW_VRAM"] = "1";
                    // 384 MB on <=8 GB GPUs eliminates all synchronous CreateCommittedResource copy-slab overflow stalls
                    // while copyslab.rs still obeys cardmem::may_grow so VRAM budget is never breached
                    psi.EnvironmentVariables["LARP_COPY_SLABS_CARD_MB"] = "384";
                }
                if (veryLowVramGpu)
                {
                    // Trim trapped D3D12MA heap free space while keeping 192 MB of recently used road/tree mips cached
                    psi.EnvironmentVariables["LARP_CARD_RESERVE_MB"] = "64";
                    psi.EnvironmentVariables["LARP_KEPT_MAX_MB"] = "192";
                }
                if (lowRamPc)
                    psi.EnvironmentVariables["LARP_PRELOAD_THREADS"] = "6";

                // Auto-wire Streamline + user-supplied MFG-Unlocker when DLSS Frame Gen is selected
                string slDir = System.IO.Path.Combine(v4Dir, "streamline");
                if (!File.Exists(System.IO.Path.Combine(slDir, "sl.interposer.dll")) && !string.IsNullOrWhiteSpace(_cfg.StreamlineDir))
                    slDir = _cfg.StreamlineDir;
                bool hasStreamline = File.Exists(System.IO.Path.Combine(slDir, "sl.interposer.dll"));

                string mfgDll = null;
                var mfgCandidates = new List<string>
                {
                    System.IO.Path.Combine(v4Dir, "mfg", "MFGUnlocker.dll"),
                    System.IO.Path.Combine(v4Dir, "mfg", "winmm.dll"),
                    System.IO.Path.Combine(v4Dir, "mfg", "version.dll"),
                    System.IO.Path.Combine(v4Dir, "winmm.dll"),
                    System.IO.Path.Combine(_rootDir, "mfg", "MFGUnlocker.dll"),
                    System.IO.Path.Combine(_rootDir, "mfg", "winmm.dll")
                };
                try
                {
                    string gameDir = System.IO.Path.GetDirectoryName(_cfg.GameExe);
                    if (!string.IsNullOrEmpty(gameDir))
                        mfgCandidates.Add(System.IO.Path.Combine(gameDir, "version.dll"));
                }
                catch { }
                foreach (var c in mfgCandidates)
                {
                    if (File.Exists(c)) { mfgDll = c; break; }
                }

                if (_cfg.FrameGenType == "dlss" && hasStreamline)
                {
                    psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = slDir;
                    psi.EnvironmentVariables["LARP_FG_BACKEND"] = "streamline";
                    if (mfgDll != null)
                    {
                        psi.EnvironmentVariables["LARP_MFG_UNLOCKER"] = "1";
                        psi.EnvironmentVariables["LARP_MFG_UNLOCKER_DLL"] = mfgDll;
                    }
                }
                else
                {
                    psi.EnvironmentVariables["LARP_MFG_UNLOCKER"] = "0";
                    psi.EnvironmentVariables["LARP_REFLEX_SLEEP"] = "skip";
                }
                string bindingsFile = System.IO.Path.Combine(v4Dir, "bindings.ini");
                if (File.Exists(bindingsFile)) psi.EnvironmentVariables["LARP_MNK_BINDINGS"] = bindingsFile;

                if (!string.IsNullOrWhiteSpace(_cfg.ExtraSwitches))
                {
                    foreach (var tok in _cfg.ExtraSwitches.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int eq = tok.IndexOf('=');
                        if (eq > 0) psi.EnvironmentVariables[tok.Substring(0, eq)] = tok.Substring(eq + 1);
                    }
                }

                var launchTime = DateTime.UtcNow;
                var recentLines = new Queue<string>();
                var proc = Process.Start(psi);
                if (proc != null)
                {
                    if (_cfg.HighProcessPriority)
                    {
                        // AboveNormal (never High) prevents 21 priority-15 threads from starving WASAPI audio & XMA decoding
                        try { proc.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
                    }
                    var logLock = new object();
                    File.WriteAllText(logPath, "# SHADDER v9.0 (DILIH 1.2.4.2 Perf + Oldest-First DirectStorage + 384 MB Card Slabs + DLSS Preset M + V4 EdgeFringeScrub + Fat LTO) - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + hw.GpuShortName + " (" + hw.VramLabel + ") | " + hw.CpuShortName + "\r\n", Encoding.UTF8);
                    Action<string> trackTail = (line) =>
                    {
                        if (string.IsNullOrWhiteSpace(line)) return;
                        recentLines.Enqueue(line);
                        while (recentLines.Count > 20) recentLines.Dequeue();
                    };
                    proc.OutputDataReceived += (s, ev) => { if (ev.Data != null) { lock (logLock) { trackTail(ev.Data); try { File.AppendAllText(logPath, ev.Data + "\r\n"); } catch { } } } };
                    proc.ErrorDataReceived += (s, ev) =>
                    {
                        if (ev.Data != null)
                        {
                            lock (logLock)
                            {
                                trackTail(ev.Data);
                                try { File.AppendAllText(logPath, "[ERR] " + ev.Data + "\r\n"); } catch { }
                            }
                        }
                    };
                    proc.EnableRaisingEvents = true;
                    proc.Exited += (s, ev) =>
                    {
                        try
                        {
                            int code = proc.ExitCode;
                            double elapsed = (DateTime.UtcNow - launchTime).TotalSeconds;
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (_homeStatusDotLabel != null) _homeStatusDotLabel.Text = "Ready (v9.0)";
                            }));
                            if ((code != 0 && elapsed < 60.0) || elapsed < 4.0)
                            {
                                string tail;
                                lock (logLock) { tail = string.Join("\n", recentLines.ToArray()); }
                                string hint = "";
                                if (code == -1073741515) // 0xC0000135 STATUS_DLL_NOT_FOUND
                                    hint = "\n\nLikely cause: Missing Microsoft Visual C++ 2015-2022 Redistributable (x64) or incomplete ZIP extraction.";
                                else if (code == -1073740791) // 0xC0000409 / Optimus DXGI failure
                                    hint = "\n\nLikely cause: Windows selected the integrated GPU or outdated GPU driver. Update NVIDIA/AMD driver and ensure High Performance GPU is selected.";
                                else if (tail.IndexOf("shader", StringComparison.OrdinalIgnoreCase) >= 0 && tail.IndexOf("missing", StringComparison.OrdinalIgnoreCase) >= 0)
                                    hint = "\n\nLikely cause: Missing engine-v4\\shader-replace files. Re-extract the full ZIP.";

                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    var openLog = MessageBox.Show(
                                        "SHADDER v9.0 stopped during startup (exit code " + code + ", after " + elapsed.ToString("0.0", CultureInfo.InvariantCulture) + "s)." + hint + "\n\n" +
                                        (string.IsNullOrWhiteSpace(tail) ? "No console output captured — check Windows Defender Protection History and install VC++ 2015-2022 x64." : tail) +
                                        "\n\nLog: " + logPath + "\n\nClick YES to open the log file.",
                                        "SHADDER v9.0 — Startup Error", MessageBoxButton.YesNo, MessageBoxImage.Error);
                                    if (openLog == MessageBoxResult.Yes && File.Exists(logPath))
                                    {
                                        try { Process.Start(new ProcessStartInfo { FileName = logPath, UseShellExecute = true }); } catch { }
                                    }
                                }));
                            }
                        }
                        catch { }
                    };
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                }
                if (_homeStatusDotLabel != null) _homeStatusDotLabel.Text = isFirstLaunch
                    ? "Warming Shaders (1st Launch: 1-4 min, do not close!)"
                    : "Running v9.0 (PID " + (proc != null ? proc.Id.ToString() : "?") + ")";
                Toast(isFirstLaunch
                    ? "First launch compiling shaders (1-4 min dark screen is normal — do NOT close!)"
                    : "SHADDER v9.0 launched \u2014 F11/Alt+Enter Fullscreen \u2022 F9 HUD \u2022 F10 Settings");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to launch Shadder v4 Engine:\n" + ex.Message, "Shadder", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LaunchGame()
        {
            SaveAll();
            if (_cfg.EngineCore == "v4_cnf")
            {
                LaunchGameV4();
                return;
            }
            if (!File.Exists(_enginePath))
            {
                MessageBox.Show("Missing engine binary:\n" + _enginePath, "Shadder", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            if (!File.Exists(_cfg.GameExe))
            {
                MessageBox.Show("Missing game executable:\n" + _cfg.GameExe, "Shadder", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var args = new StringBuilder();
            args.Append("play \"").Append(_cfg.GameExe).Append("\"");
            if (_cfg.ConsoleProfile == "series-s") args.Append(" --series-s");
            args.Append(" --dlss ").Append(_cfg.DlssMode);
            if (_cfg.FrameGenType != "off" && _cfg.FrameGenX != "0")
                args.Append(" --fg-type ").Append(_cfg.FrameGenType).Append(" --framegen ").Append(_cfg.FrameGenX);
            args.Append(" --fps ").Append(_cfg.FpsCap);

            Action<string, string> addSet = (k, v) =>
            {
                if (!string.IsNullOrEmpty(v))
                    args.Append(" --set ").Append(k).Append('=').Append(v);
            };

            addSet("DARNER_DATA_DIR", _cfg.DataDir);
            addSet("DARNER_CACHE_DIR", _cfg.CacheDir);
            addSet("DARNER_LOG_DIR", _cfg.LogDir);
            addSet("DARNER_STREAMLINE_DIR", _cfg.StreamlineDir);
            addSet("DARNER_FIDELITYFX_DIR", _cfg.FidelityFxDir);
            addSet("DARNER_MENU_FILE", _menuSettingsPath);
            addSet("DARNER_MENU_S_RES", _cfg.RenderRes);
            addSet("DARNER_SHARPEN", _cfg.Sharpen);
            addSet("DARNER_SHADOW_LIFT", _cfg.ShadowLift);
            addSet("DARNER_SUBMIT_SPLIT", "2");
            addSet("DARNER_OFF_LINE", "1");
            addSet("DARNER_SUBMIT_PIPE", "1");
            addSet("DARNER_FRONT_SIFT", "1");
            addSet("DARNER_PRESENT_QUEUE", "1");
            addSet("DARNER_PLACED_REUSE", "1");
            addSet("DARNER_LAND_THREADS", "8");
            addSet("DARNER_LAND_SKIP", "1");
            addSet("DARNER_SCREEN_WAIT_MS", "500");
            addSet("DARNER_TEXTURE_SOFT_MB", "1400");
            addSet("DARNER_TEXTURE_ROOM_PERCENT", "92");
            addSet("DARNER_SLOT_EVICT_PERCENT", "94");
            addSet("DARNER_TEXTURE_QUALITY", _cfg.TextureQuality);
            addSet("DARNER_POOL_SMALL", _cfg.PoolSmall);
            if (_cfg.OwnCardTexMb != "0") addSet("DARNER_TEX_PARK_OWN_MB", _cfg.OwnCardTexMb);
            addSet("DARNER_TEX_PARK", _cfg.TexPark);
            addSet("DARNER_TEX_PARK_PERCENT", _cfg.TexParkPercent);
            addSet("DARNER_STREAM_RETIRE", _cfg.StreamRetire ? "1" : "0");
            addSet("DARNER_MIP_BIAS", _cfg.MipBias);
            addSet("DARNER_AMBIENT", _cfg.Ambient);
            addSet("DARNER_AMBIENT_AIR", _cfg.AmbientAir);
            addSet("DARNER_AMBIENT_CHROMA_SCRUB", _cfg.ChromaScrub ? "1" : "0");
            addSet("DARNER_BVH_MISS", _cfg.BvhMiss ? "1" : "0");
            addSet("DARNER_NAN_SCRUB", _cfg.NanScrub ? "1" : "0");
            addSet("DARNER_HEAP_HOOKS", _cfg.HeapHooks ? "1" : "0");
            addSet("DARNER_ASK_JOIN_COST", _cfg.AskJoinCost ? "1" : "0");
            addSet("DARNER_TITLE_PRIORITY_MAX", _cfg.TitlePriorityCap ? "0" : "2");
            addSet("DARNER_PAGE_BUFFERS", _cfg.PageBuffers);

            if (!string.IsNullOrWhiteSpace(_cfg.ExtraSwitches))
            {
                foreach (var tok in _cfg.ExtraSwitches.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (tok.Contains("=")) args.Append(" --set ").Append(tok);
                }
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _enginePath,
                    Arguments = args.ToString(),
                    WorkingDirectory = System.IO.Path.GetDirectoryName(_cfg.GameExe),
                    UseShellExecute = false
                };
                psi.EnvironmentVariables["DARNER_DATA_DIR"] = _cfg.DataDir;
                psi.EnvironmentVariables["DARNER_CACHE_DIR"] = _cfg.CacheDir;
                psi.EnvironmentVariables["DARNER_LOG_DIR"] = _cfg.LogDir;
                psi.EnvironmentVariables["DARNER_STREAMLINE_DIR"] = _cfg.StreamlineDir;
                psi.EnvironmentVariables["DARNER_FIDELITYFX_DIR"] = _cfg.FidelityFxDir;
                psi.EnvironmentVariables["DARNER_MENU_FILE"] = _menuSettingsPath;

                var proc = Process.Start(psi);
                if (proc != null && _cfg.HighProcessPriority)
                {
                    try { proc.PriorityClass = ProcessPriorityClass.High; } catch { }
                }
                if (_homeStatusDotLabel != null) _homeStatusDotLabel.Text = "Running (PID " + (proc != null ? proc.Id.ToString() : "?") + ")";
                Toast("Shadder Engine launched — F1 Overlay • F3 HUD");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to launch Shadder Engine:\n" + ex.Message, "Shadder", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LaunchEngineAction(string verb)
        {
            if (!File.Exists(_enginePath)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _enginePath,
                    Arguments = verb + " \"" + System.IO.Path.GetDirectoryName(_cfg.GameExe) + "\"",
                    WorkingDirectory = System.IO.Path.GetDirectoryName(_cfg.GameExe),
                    UseShellExecute = true
                });
                Toast("Started '" + verb + "' in Shadder console.");
            }
            catch (Exception ex) { Toast("Failed: " + ex.Message); }
        }

        private void OpenFolder(string path)
        {
            try
            {
                if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
                else Toast("Folder not found: " + path);
            }
            catch { }
        }

        private void RefreshTelemetry()
        {
            if (_telemetryText == null) return;
            try
            {
                if (!Directory.Exists(_cfg.LogDir)) { _telemetryText.Text = "No log directory found yet."; return; }
                var latestV4 = new DirectoryInfo(_cfg.LogDir).GetFiles("shadder-*.log").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                if (_cfg.EngineCore == "v4_cnf" && latestV4 != null)
                {
                    var fi = latestV4;
                    string lastPresent = null, lastFps = null;
                    using (var fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        fs.Seek(Math.Max(0, fs.Length - 262144), SeekOrigin.Begin);
                        using (var sr = new StreamReader(fs))
                        {
                            string line;
                            while ((line = sr.ReadLine()) != null)
                            {
                                if (line.Contains("times between presents over")) lastPresent = line;
                                else if (line.Contains("ms/frame (")) lastFps = line;
                            }
                        }
                    }
                    var sb4 = new StringBuilder();
                    sb4.AppendLine("Log: " + fi.Name + " (" + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm") + ")");
                    if (lastFps != null)
                    {
                        var m = Regex.Match(lastFps, @"([0-9.]+ fps, [0-9.]+ ms/frame \([^)]+\), \d+ draws/frame)");
                        if (m.Success) sb4.AppendLine("Performance: " + m.Groups[1].Value);
                    }
                    if (lastPresent != null)
                    {
                        var m = Regex.Match(lastPresent, @"median ([0-9.]+), 95th percentile ([0-9.]+), 99th ([0-9.]+), longest ([0-9.]+)");
                        if (m.Success) sb4.AppendLine("Pacing: median " + m.Groups[1].Value + " ms  |  p95 " + m.Groups[2].Value + " ms  |  longest " + m.Groups[4].Value + " ms");
                    }
                    _telemetryText.Text = sb4.ToString().Trim();
                    return;
                }
                var latest = new DirectoryInfo(_cfg.LogDir).GetFiles("darner-play-*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
                if (latest == null) { _telemetryText.Text = "No play logs yet — click Play Game to start."; return; }

                string lastFrame = null, lastLedger = null, lastCard = null;
                using (var fs = new FileStream(latest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(Math.Max(0, fs.Length - 262144), SeekOrigin.Begin);
                    using (var sr = new StreamReader(fs))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Contains("frame times:")) lastFrame = line;
                            else if (line.Contains("DXGI local used")) lastLedger = line;
                            else if (line.Contains("card time of the title's lists")) lastCard = line;
                        }
                    }
                }
                var sb = new StringBuilder();
                sb.AppendLine("Log: " + latest.Name + " (" + latest.LastWriteTime.ToString("yyyy-MM-dd HH:mm") + ")");
                if (lastFrame != null)
                {
                    var m = Regex.Match(lastFrame, @"median ([0-9.]+) ms, p95 ([0-9.]+),.*longest ([0-9.]+)");
                    if (m.Success) sb.AppendLine("Frame Time: median " + m.Groups[1].Value + " ms  |  p95 " + m.Groups[2].Value + " ms  |  longest " + m.Groups[3].Value + " ms");
                }
                if (lastCard != null)
                {
                    var m = Regex.Match(lastCard, @"frames: ([0-9.]+ ms in \d+ lists)");
                    if (m.Success) sb.AppendLine("GPU Work: " + m.Groups[1].Value);
                }
                if (lastLedger != null)
                {
                    var m = Regex.Match(lastLedger, @"DXGI local used (\d+) of budget (\d+) MB.*DXGI used (\d+) MB");
                    if (m.Success) sb.AppendLine("Memory: VRAM " + m.Groups[1].Value + " / " + m.Groups[2].Value + " MB  |  Shared " + m.Groups[3].Value + " MB");
                }
                _telemetryText.Text = sb.ToString().Trim();
            }
            catch (Exception ex) { _telemetryText.Text = "Telemetry unavailable: " + ex.Message; }
        }

        private void Toast(string msg)
        {
            if (_toastBanner == null) return;
            _toastText.Text = msg;
            var anim = new DoubleAnimationUsingKeyFrames();
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))));
            anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2600))));
            anim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3100))));
            _toastBanner.BeginAnimation(OpacityProperty, anim);
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new MainWindow());
        }
    }
}
