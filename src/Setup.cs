using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

[assembly: AssemblyTitle("VISION Launcher Setup")]
[assembly: AssemblyProduct("VISION Launcher")]
[assembly: AssemblyVersion("5.3.10.0")]
[assembly: AssemblyFileVersion("5.3.10.0")]
[assembly: AssemblyInformationalVersion("5.3.10")]

namespace ReVIvedRadminSetup
{
    public class SetupWindow : Window
    {
        public const string SetupVersion = "5.3.10";

        private static readonly Brush BgWindow = Hex("#061911");
        private static readonly Brush BgBar = Hex("#0C281D");
        private static readonly Brush BgInput = Hex("#1D4836");
        private static readonly Brush BorderCol = Hex("#42745A");
        private static readonly Brush AccentCoral = Hex("#FF6171");
        private static readonly Brush AccentGreen = Hex("#64EDAB");
        private static readonly Brush TextMain = Hex("#FFF7EB");
        private static readonly Brush TextSub = Hex("#D0DFD6");
        private static readonly Brush SunsetGrad = MakeSunset();

        private enum Stage { Ready, Extracting, Installed, Failed, LaunchFailed }
        private Stage _stage;
        private string _detail = "";
        private TextBlock _versionLabel, _buttonLabel, _detailLabel;
        private System.Windows.Shapes.Path _actionIcon;
        private Border _dot;

        private static string DetectSystemLang()
        {
            try
            {
                string ui = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
                if (ui == "ru") return "ru";
                if (ui == "uk") return "uk";
                return "en";
            }
            catch { return "en"; }
        }

        private string _lang = DetectSystemLang();
        private TextBlock _tbTitle, _heroSub, _lblDir, _status;
        private TextBox _pathBox;
        private CheckBox _chkDesktop, _chkLaunch;
        private ProgressBar _prog;
        private Button _btnInstall, _btnBrowse;
        private Button _btnRu, _btnEn, _btnUk;

        private static readonly Dictionary<string, string[]> Strs = new Dictionary<string, string[]>
        {
            { "tb",       new[] { "Установка", "Setup", "Встановлення" } },
            { "version",  new[] { "Версия лаунчера", "Launcher version", "Версія лаунчера" } },
            { "hero_sub", new[] { "Лаунчер, ресурсы и исходный код. Игра, сервер и сторонние моды не входят в эту сборку.", "Launcher, assets and source. Game, server and third-party mods are not bundled in this edition.", "Лаунчер, ресурси та вихідний код. Гра, сервер і сторонні моди не входять до цієї збірки." } },
            { "dir_lbl",  new[] { "Папка установки", "Install folder", "Папка встановлення" } },
            { "browse",   new[] { "Обзор", "Browse", "Огляд" } },
            { "shortcut", new[] { "Создать ярлык на рабочем столе", "Create a desktop shortcut", "Створити ярлик на робочому столі" } },
            { "launch",   new[] { "Запустить лаунчер после установки", "Start the launcher after installation", "Запустити лаунчер після встановлення" } },
            { "install",  new[] { "Установить", "Install", "Встановити" } },
            { "ready",    new[] { "Готово к установке", "Ready to install", "Готово до встановлення" } },
            { "extract",  new[] { "Распаковка файлов", "Extracting files", "Розпакування файлів" } },
            { "done",     new[] { "Установка завершена", "Installation complete", "Встановлення завершено" } },
            { "done_btn", new[] { "Готово", "Done", "Готово" } },
            { "err",      new[] { "Ошибка установки", "Installation failed", "Помилка встановлення" } },
            { "launch_err", new[] { "Установлено, но запуск не удался", "Installed, but could not start", "Встановлено, але запуск не вдався" } },
            { "retry",    new[] { "Повторить", "Retry", "Повторити" } },
            { "close",    new[] { "Закрыть", "Close", "Закрити" } }
        };

        private string T(string k)
        {
            string[] a;
            if (!Strs.TryGetValue(k, out a)) return k;
            int idx = _lang == "en" ? 1 : (_lang == "uk" ? 2 : 0);
            return a[idx];
        }

        private static SolidColorBrush Hex(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
            b.Freeze();
            return b;
        }

        private static LinearGradientBrush MakeSunset()
        {
            var g = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#FFB776"),
                (Color)ColorConverter.ConvertFromString("#FF6171"),
                16);
            g.Freeze();
            return g;
        }

        private static BitmapImage LoadImg(string name)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    if (s == null) return null;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = s;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        private void ApplyTheme()
        {
            const string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style TargetType='Button'>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='HorizontalContentAlignment' Value='Center'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='6,0'/>
        <Setter Property='VerticalContentAlignment' Value='Center'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Grid x:Name='surface' RenderTransformOrigin='0.5,0.5'>
                        <Grid.RenderTransform><ScaleTransform/></Grid.RenderTransform>
                        <Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='18' Opacity='0.74'/>
                        <Border x:Name='lens' CornerRadius='18' IsHitTestVisible='False'/>
                        <Border x:Name='gloss' CornerRadius='18' BorderThickness='1' IsHitTestVisible='False'>
                            <Border.BorderBrush><LinearGradientBrush StartPoint='0.2,0' EndPoint='0.8,1'>
                                <GradientStop Color='#CEFFFFFF' Offset='0'/><GradientStop Color='#22D0F4FF' Offset='0.29'/>
                                <GradientStop Color='#18FFC5E5' Offset='0.72'/><GradientStop Color='#ABFFF1DD' Offset='1'/>
                            </LinearGradientBrush></Border.BorderBrush>
                            <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>
                                <GradientStop Color='#38FFFFFF' Offset='0'/><GradientStop Color='#09FFFFFF' Offset='0.34'/>
                                <GradientStop Color='#09031931' Offset='0.72'/><GradientStop Color='#20BAE9FF' Offset='1'/>
                            </LinearGradientBrush></Border.Background>
                        </Border>
                        <Border x:Name='reflection' IsHitTestVisible='False' CornerRadius='18' Opacity='0'/>
                        <Border x:Name='state' CornerRadius='18' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' Background='Transparent'/>
                        <Viewbox Margin='{TemplateBinding Padding}' Stretch='Uniform' StretchDirection='DownOnly'
                                 VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'>
                            <ContentPresenter/>
                        </Viewbox>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='state' Property='BorderBrush' Value='#FFF7EB'/>
                            <Setter TargetName='state' Property='BorderThickness' Value='1'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='state' Property='Background' Value='#20FFFFFF'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='state' Property='Background' Value='#22000000'/>
                            <Trigger.EnterActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='0.97' Duration='0:0:0.07'/>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='0.97' Duration='0:0:0.07'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.EnterActions>
                            <Trigger.ExitActions>
                                <BeginStoryboard><Storyboard>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleX)' To='1' Duration='0:0:0.13'/>
                                    <DoubleAnimation Storyboard.TargetName='surface' Storyboard.TargetProperty='(UIElement.RenderTransform).(ScaleTransform.ScaleY)' To='1' Duration='0:0:0.13'/>
                                </Storyboard></BeginStoryboard>
                            </Trigger.ExitActions>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='surface' Property='Opacity' Value='0.48'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='TextBox'>
        <Setter Property='CaretBrush' Value='#FFF7EB'/>
        <Setter Property='SelectionBrush' Value='#FF6171'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='TextBox'>
                    <Border x:Name='frame' CornerRadius='10' BorderThickness='1' BorderBrush='#42745A' Background='#0D271C'>
                        <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Margin='12,0'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='frame' Property='BorderBrush' Value='#FF6171'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='frame' Property='Opacity' Value='0.7'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='CheckBox'>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='CheckBox'>
                    <StackPanel x:Name='line' Orientation='Horizontal' Background='Transparent' VerticalAlignment='Center'>
                        <Border x:Name='box' Width='18' Height='18' CornerRadius='4' Background='#0D271C'
                                BorderBrush='#80A791' BorderThickness='1' Margin='0,0,10,0'>
                            <Path x:Name='mark' Visibility='Collapsed' Data='M0 4 L3.5 8 L10 0' Stroke='#061911' StrokeThickness='2'
                                  StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
                                  HorizontalAlignment='Center' VerticalAlignment='Center'/>
                        </Border>
                        <ContentPresenter VerticalAlignment='Center'/>
                    </StackPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='box' Property='Background' Value='#FF6171'/>
                            <Setter TargetName='box' Property='BorderBrush' Value='#FF6171'/>
                            <Setter TargetName='mark' Property='Visibility' Value='Visible'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='box' Property='BorderBrush' Value='#FFF7EB'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='box' Property='BorderBrush' Value='#FFF7EB'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='line' Property='Opacity' Value='0.7'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='ProgressBar'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ProgressBar'>
                    <Grid>
                        <Border x:Name='PART_Track' Background='#1D4836' CornerRadius='2'/>
                        <Border x:Name='PART_Indicator' HorizontalAlignment='Left' Background='{TemplateBinding Foreground}' CornerRadius='2'/>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
            var styles = (ResourceDictionary)XamlReader.Parse(xaml);
            foreach (var type in new[] { typeof(Button), typeof(TextBox), typeof(CheckBox) })
                ((Style)styles[type]).Setters.Add(new Setter(Control.FontFamilyProperty, FontFamily));
            Resources.MergedDictionaries.Add(styles);
        }

        private static System.Windows.Shapes.Path LineIcon(string data, Brush color)
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data), Stroke = color, StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static void Reveal(FrameworkElement item, int delay)
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var move = new TranslateTransform();
            item.RenderTransform = move;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var time = TimeSpan.FromMilliseconds(360);
            var begin = TimeSpan.FromMilliseconds(delay);
            item.Opacity = 0;
            item.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease, BeginTime = begin });
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, time) { EasingFunction = ease, BeginTime = begin });
        }

        private sealed class CapsuleEffect : System.Windows.Media.Effects.ShaderEffect
        {
            private static readonly System.Windows.Media.Effects.PixelShader Shader = BuildShader();
            private static System.Windows.Media.Effects.PixelShader BuildShader()
            {
                var shader=new System.Windows.Media.Effects.PixelShader();
                using(var stream=new MemoryStream(Convert.FromBase64String("AAL///7/KwBDVEFCHAAAAH8AAAAAAv//AgAAABwAAAAAgQAAeAAAAEQAAAADAAAAAQACAFAAAAAAAAAAYAAAAAIAAAABAAIAaAAAAAAAAABiYWNrZHJvcACrq6sEAAwAAQABAAEAAAAAAAAAc2l6ZQCrq6sBAAMAAQACAAEAAAAAAAAAcHNfMl8wAE1pY3Jvc29mdCAoUikgSExTTCBTaGFkZXIgQ29tcGlsZXIgMTAuMQCrUQAABQEAD6AAAAC/AAAAPwAAAAAAAIA/UQAABQIAD6B7FK4+vHSTPKRwPT8K1yM+UQAABQMAD6CuRyG/FK5HvwAAAACamRk/HwAAAgAAAIAAAAOwHwAAAgAAAJAACA+gAgAAAwAAA4AAAOSwAQAAoAUAAAMAAAyAAAAbgAAAG6AKAAADAQAIgAAAVaAAAACgBQAAAwEAAYABAP+AAQBVoAEAAAIBAAKAAQBVoAQAAAQBAAaAAADSoAEAVYABAACBCwAAAwIAA4ABAMmAAQCqoAsAAAMBAAKAAAD/gAIAAIELAAADAQAEgAAAqoACAFWBCgAAAwAACIACAACAAQBVgAoAAAMAAASAAgBVgAEAqoAEAAAEAAADgAAA5IAAAOSgAAAbgVoAAAQAAASAAADkgAAA5IABAKqgBQAAAwAACIABAACAAQAAgAYAAAIAAAiAAAD/gAUAAAMBAAKAAAD/gAAAqoAEAAAEAAAEgAAAqoAAAP+BAQD/oAUAAAMAAASAAQAAgAAAqoAGAAACAAAIgAEAAIAFAAADAAAUgAAAqoADAP+gAQAAAgEAEoABAFWABQAAAwEAAYABAFWAAQBVgAUAAAMBAAGAAQAAgAEAAIAEAAAEAQACgAEAAIACAACgAgBVoAUAAAMBAAGAAQAAgAEAAIAGAAACAgABgAAAAKAGAAACAgACgAAAVaAFAAADAQAMgAAAG4ACABuAWgAABAAAAYAAAOSAAwDkoAMAqqAFAAADAAABgAAA/4AAAACABQAAAwAAAYAAAACAAAAAgAQAAAQAAAGAAAAAgAIAqqACAP+gBAAABAIAA4ABABuAAQBVgQAA5LBCAAADAgAPgAIA5IAACOSgBQAAAwAAAoAAAACAAQAAgAQAAAQAAAGAAQAAgAAAAIEBAP+gBAAABAEAD4ACAOSAAAAAgAAAVYAFAAADAAAPgAAAqoABAOSAAQAAAgAID4AAAOSA//8AAA=="))) shader.SetStreamSource(stream);
                shader.Freeze();
                return shader;
            }
            private static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(CapsuleEffect),0,System.Windows.Media.Effects.SamplingMode.Bilinear);
            private static readonly DependencyProperty DimensionsProperty=DependencyProperty.Register("Dimensions",typeof(Point),typeof(CapsuleEffect),new UIPropertyMetadata(new Point(1,1),PixelShaderConstantCallback(0)));
            public CapsuleEffect(){
                PixelShader=Shader;
                UpdateShaderValue(InputProperty);
                UpdateShaderValue(DimensionsProperty);
            }
            public void Resize(double w,double h){ SetValue(DimensionsProperty,new Point(Math.Max(1,w),Math.Max(1,h))); }
        }

        private static void ButtonReady(object sender,RoutedEventArgs args)
        {
            var b=(Button)sender;
            b.SizeChanged-=GlassSize;
            b.SizeChanged+=GlassSize;
            StyleGlass(b);
        }
        private static void GlassSize(object sender,SizeChangedEventArgs args){StyleGlass((Button)sender);}
        private static void StyleGlass(Button b)
        {
            if(b.Template==null || b.ActualWidth<1 || b.ActualHeight<1)return;
            var lens=b.Template.FindName("lens",b) as Border;
            if(lens==null || Equals(b.Tag,"GlassNav"))return;
            var radius=new CornerRadius(Math.Min(b.ActualWidth,b.ActualHeight)*(Equals(b.Tag,"WindowKey")?0.40:0.5));
            foreach(string key in new[]{"bd","lens","reflection","gloss","state"}){
                var part=b.Template.FindName(key,b) as Border;
                if(part!=null)part.CornerRadius=radius;
            }
            var fx=lens.Effect as CapsuleEffect;
            if(fx==null){fx=new CapsuleEffect();lens.Effect=fx;}
            fx.Resize(b.ActualWidth,b.ActualHeight);
            if(lens.Tag!=null)return;
            lens.Background=Brushes.Transparent;
            // Reconstruct the local background without sampling controls or their text.
            for(Visual parent=VisualTreeHelper.GetParent(b) as Visual;parent!=null;parent=VisualTreeHelper.GetParent(parent) as Visual)
            {
                var panel=parent as Panel;
                var border=parent as Border;
                Brush fill=panel!=null?panel.Background:border!=null?border.Background:null;
                if(fill==null || fill==Brushes.Transparent)continue;
                var frame=(FrameworkElement)parent;
                if(frame.ActualWidth<1 || frame.ActualHeight<1)continue;
                var pos=b.TransformToAncestor(parent).TransformBounds(new Rect(b.RenderSize));
                if(pos.IsEmpty || pos.Width<=0 || pos.Height<=0)continue;
                var drawing=new GeometryDrawing(fill,null,new RectangleGeometry(new Rect(frame.RenderSize)));
                lens.Background=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=pos,Opacity=0.23};
                break;
            }
        }

        private Border _lit;
        private void TrackReflection(object sender,System.Windows.Input.MouseEventArgs args)
        {
            var node=args.OriginalSource as Visual;
            while(node!=null && !(node is Button)) node=VisualTreeHelper.GetParent(node) as Visual;
            var button=node as Button;
            var light=button==null || Equals(button.Tag,"GlassNav") || button.Template==null ? null : button.Template.FindName("reflection",button) as Border;
            if(light!=_lit)
            {
                if(_lit!=null) _lit.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(170)));
                _lit=light;
                if(light!=null) {
                    light.Background=new RadialGradientBrush(Color.FromArgb(86,255,255,255),Colors.Transparent){RadiusX=0.44,RadiusY=1.1};
                    light.BeginAnimation(OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(130)));
                }
            }
            if(light==null || !(light.Background is RadialGradientBrush) || light.ActualWidth<1 || light.ActualHeight<1)return;
            Point p=args.GetPosition(light);
            var brush=(RadialGradientBrush)light.Background;
            brush.Center=brush.GradientOrigin=new Point(p.X/light.ActualWidth,p.Y/light.ActualHeight*0.65);
        }

        private int _percent;
        private void Progress(int value)
        {
            _percent=value;
            double from=_prog.Value;
            _prog.BeginAnimation(ProgressBar.ValueProperty,null);
            _prog.Value=value;
            if(value>from && SystemParameters.ClientAreaAnimation)
                _prog.BeginAnimation(ProgressBar.ValueProperty,new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(160)){
                    EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }

        public SetupWindow()
        {
            Title = "VIsion Setup v" + SetupVersion;
            var ico = LoadImg("revi-icon.png");
            if (ico != null) Icon = ico;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44 * Math.Min(1, Math.Min(SystemParameters.WorkArea.Width / 900, SystemParameters.WorkArea.Height / 620)), CornerRadius = new CornerRadius(10), GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(0), UseAeroCaptionButtons = false
            });
            const double canvasWidth = 900, canvasHeight = 620;
            double scale = Math.Min(1, Math.Min(SystemParameters.WorkArea.Width / canvasWidth, SystemParameters.WorkArea.Height / canvasHeight));
            Width = Math.Floor(canvasWidth * scale);
            Height = Math.Floor(canvasHeight * scale);
            Background = BgWindow;
            Foreground = TextMain;
            FontFamily = new FontFamily(System.IO.Packaging.PackUriHelper.Create(new Uri("application:///")), "/" + typeof(SetupWindow).Assembly.GetName().Name + ";component/fonts/#Flight Round");
            FontSize = 14;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ApplyTheme();
            PreviewMouseMove+=TrackReflection;

            FontFamily display = new FontFamily(System.IO.Packaging.PackUriHelper.Create(new Uri("application:///")), "/" + typeof(SetupWindow).Assembly.GetName().Name + ";component/fonts/#GTA Russian");
            try
            {
                string tmpDir = Path.Combine(Path.GetTempPath(), "ReVIved-fonts");
                Directory.CreateDirectory(tmpDir);
                string tmpTtf = Path.Combine(tmpDir, "GTA-Russian.ttf");
                if (!File.Exists(tmpTtf))
                {
                    using (var rs = typeof(SetupWindow).Assembly.GetManifestResourceStream("VIsion-Setup.g.resources"))
                    {
                        if (rs != null)
                        {
                            using (var rr = new System.Resources.ResourceReader(rs))
                            {
                                var en = rr.GetEnumerator();
                                while (en.MoveNext())
                                {
                                    if (string.Equals(en.Key as string, "fonts/gta-russian.ttf", StringComparison.OrdinalIgnoreCase) && en.Value is Stream)
                                    {
                                        using (var fs = File.Create(tmpTtf)) ((Stream)en.Value).CopyTo(fs);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                if (File.Exists(tmpTtf))
                    display = new FontFamily(new Uri(tmpDir.TrimEnd('\\') + "\\"), "./#GTA Russian");
            }
            catch { }
            Func<string, double, Brush, double, double, FrameworkElement> makeGta = (txt, fsz, fill, sw, gap) =>
            {
                var gg = new GeometryGroup();
                var tf = new Typeface(display, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                double xx = 0.0;
                string sf = txt ?? "";
                for (int ii = 0; ii < sf.Length; ii++)
                {
                    string ch = sf[ii].ToString();
                    var ft = new FormattedText(ch, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, fsz, fill);
                    if (ch != " ")
                    {
                        var cg = ft.BuildGeometry(new Point(xx, 0));
                        if (cg != null && !cg.IsEmpty()) gg.Children.Add(cg);
                    }
                    xx += ft.WidthIncludingTrailingWhitespace + (ch == " " ? fsz * 0.16 : gap);
                }
                gg.Freeze();
                var gr = new Grid { SnapsToDevicePixels = true };
                if (sw > 0)
                {
                    gr.Children.Add(new System.Windows.Shapes.Path
                    {
                        Data = gg,
                        Stroke = Hex("#0A0C1A"),
                        StrokeThickness = sw * 2.0,
                        StrokeLineJoin = PenLineJoin.Round,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    });
                }
                gr.Children.Add(new System.Windows.Shapes.Path { Data = gg, Fill = fill });
                return gr;
            };
            var canvas = new DockPanel { Width = canvasWidth - 2, Height = canvasHeight - 2, Background = BgWindow };
            var hero = new Grid { Height=210, ClipToBounds=true, Background=BgBar };
            DockPanel.SetDock(hero,Dock.Top);
            canvas.Children.Add(hero);
            var root = new DockPanel { Background = new LinearGradientBrush(Color.FromRgb(16,49,37),Color.FromRgb(5,20,16),75) };
            canvas.Children.Add(root);
            var titleBar = new DockPanel { Height=44, VerticalAlignment=VerticalAlignment.Top,LastChildFill=false, Background=Hex("#63061911") };
            var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
            DockPanel.SetDock(controls, Dock.Right);
            titleBar.Children.Add(controls);
            Func<string, string, Button> language = (code, label) =>
            {
                var b = new Button { Content = label, Tag="WindowKey",Width = 54, Height = 26, FontSize = 12, Margin = new Thickness(4, 0, 0, 0) };
                WindowChrome.SetIsHitTestVisibleInChrome(b, true);
                b.Click += (s, e) => { _lang = code; ApplyLanguage(); };
                controls.Children.Add(b);
                return b;
            };
            _btnRu = language("ru", "RU");
            _btnEn = language("en", "EN");
            _btnUk = language("uk", "UA");
            controls.Children.Add(new Border { Width = 1, Height = 16, Background = BorderCol, Margin = new Thickness(10, 0, 8, 0) });
            _close = new Button { Content = LineIcon("M0 0L10 10 M0 10L10 0", TextMain), Tag="WindowKey",Width = 54, Height = 26, Background = Brushes.Transparent };
            WindowChrome.SetIsHitTestVisibleInChrome(_close, true);
            _close.Click += (s, e) => Close();
            controls.Children.Add(_close);
            var scene=LoadImg("coast-pair.png");
            var art=new Border{RenderTransformOrigin=new Point(.69,.48)};
            if(scene!=null)art.Background=new ImageBrush(scene){
                Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top};
            hero.Children.Add(art);
            var shade=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(239,5,21,18),0));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(175,5,21,18),.32));
            shade.GradientStops.Add(new GradientStop(Colors.Transparent,.68));
            hero.Children.Add(new Border{Background=shade});
            var titles=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(34,33,0,0)};
            var heroBrand=new StackPanel{Orientation=Orientation.Horizontal};
            heroBrand.Children.Add(new Image{Source=Icon,Width=60,Height=60,Margin=new Thickness(0,0,14,0)});
            heroBrand.Children.Add(makeGta("VIsion",62,TextMain,2.8,2.6));
            titles.Children.Add(heroBrand);
            titles.Children.Add(new TextBlock{Text="Launcher",FontWeight=FontWeights.Bold,FontSize=20,Foreground=TextMain,Margin=new Thickness(2,6,0,0)});
            hero.Children.Add(titles);
            var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(26,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            brand.Children.Add(new Image{Source=Icon,Width=25,Height=25});
            brand.Children.Add(new TextBlock{Text="GTA VI",FontSize=14,FontWeight=FontWeights.Bold,Foreground=TextMain,Margin=new Thickness(10,0,0,0)});
            titleBar.Children.Add(brand);
            hero.Children.Add(titleBar);
            var footer = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(36,0,36,22) };
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);
            _prog = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, Foreground = SunsetGrad };

            var foot = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            _btnInstall = new Button { Width = 216, Height = 50, Background = new LinearGradientBrush(Color.FromRgb(237,66,90),Color.FromRgb(151,27,62),35), Foreground = TextMain };
            var action = new StackPanel { Orientation = Orientation.Horizontal };
            _actionIcon = LineIcon("M8 0V11 M3 6L8 11L13 6 M0 12V16H16V12", TextMain);
            action.Children.Add(_actionIcon);
            _buttonLabel = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 15, Foreground = TextMain, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            action.Children.Add(_buttonLabel);
            _btnInstall.Content = action;
            _btnInstall.Click += (s, e) =>
            {
                if (_stage == Stage.Installed || _stage == Stage.LaunchFailed) Close();
                else if (_stage != Stage.Extracting) StartInstall();
            };
            DockPanel.SetDock(_btnInstall, Dock.Right);
            foot.Children.Add(_btnInstall);
            var message = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            _dot = new Border { Width = 9, Height = 9, Background = AccentGreen, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 10, 0) };
            line.Children.Add(_dot);
            _status = new TextBlock { Foreground = TextMain, FontSize = 14 };
            line.Children.Add(_status);
            message.Children.Add(line);
            _detailLabel = new TextBlock { FontSize = 12, Foreground = TextSub, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(19, 4, 0, 0) };
            message.Children.Add(_detailLabel);
            footer.Children.Add(message);
            _prog.Margin = new Thickness(0,12,0,0);
            footer.Children.Add(_prog);
            var versionRow = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _versionLabel = new TextBlock { FontSize = 13, Foreground = TextSub };
            versionRow.Children.Add(_versionLabel);
            versionRow.Children.Add(makeGta("v" + SetupVersion, 22, AccentGreen, 1.5, 1.5));
            foot.Children.Add(versionRow);
            footer.Children.Add(foot);

            var form = new StackPanel();
            _tbTitle = new TextBlock { FontWeight = FontWeights.ExtraBold, FontSize = 25, Foreground = TextMain, Margin = new Thickness(0,0,0,4) };
            form.Children.Add(_tbTitle);
            _heroSub = new TextBlock { FontSize = 14, LineHeight = 20, Foreground = TextSub, TextWrapping = TextWrapping.Wrap };
            form.Children.Add(_heroSub);
            _lblDir = new TextBlock { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = TextMain, Margin = new Thickness(0, 15, 0, 7) };
            form.Children.Add(_lblDir);
            var pathRow = new DockPanel();
            _btnBrowse = new Button { Width = 144, Height = 44, Background = BgInput, Foreground = TextMain, Margin = new Thickness(10, 0, 0, 0) };
            var browse = new StackPanel { Orientation = Orientation.Horizontal };
            browse.Children.Add(LineIcon("M0 2H6L8 4H17V15H0Z M0 7H17", TextMain));
            _browseLabel = new TextBlock { FontSize = 14, Margin = new Thickness(8, 0, 0, 0), Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center };
            browse.Children.Add(_browseLabel);
            _btnBrowse.Content = browse;
            _btnBrowse.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = _pathBox.Text })
                {
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        _pathBox.Text = Path.Combine(dlg.SelectedPath, "VIsion");
                }
            };
            DockPanel.SetDock(_btnBrowse, Dock.Right);
            pathRow.Children.Add(_btnBrowse);
            _pathBox = new TextBox { Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VIsion"),
                Height = 44, TextWrapping = TextWrapping.Wrap, Foreground = TextMain, FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center };
            _pathBox.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = _pathBox });
            _pathBox.TextChanged += (s, e) => UpdateState();
            pathRow.Children.Add(_pathBox);
            form.Children.Add(pathRow);

            _chkDesktop = new CheckBox { IsChecked = true, Foreground = TextMain, FontSize = 14, Margin = new Thickness(0, 15, 0, 10) };
            _chkLaunch = new CheckBox { IsChecked = true, Foreground = TextMain, FontSize = 14 };
            form.Children.Add(_chkDesktop);
            form.Children.Add(_chkLaunch);
            var tint=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.72,1)};
            tint.GradientStops.Add(new GradientStop(Color.FromArgb(98,166,220,196),0));
            tint.GradientStops.Add(new GradientStop(Color.FromArgb(148,22,65,49),.48));
            tint.GradientStops.Add(new GradientStop(Color.FromArgb(130,15,49,37),1));
            var rim=new LinearGradientBrush(Color.FromArgb(190,250,255,250),Color.FromArgb(53,183,238,212),45);
            var card=new Border {Child=form,Padding=new Thickness(22,14,22,12),CornerRadius=new CornerRadius(24),
                BorderThickness=new Thickness(1), BorderBrush=rim,Background=tint,Margin=new Thickness(22,14,22,14)};
            root.Children.Add(card);
            foreach(var b in new[]{_btnRu,_btnEn,_btnUk,_close,_btnBrowse,_btnInstall})b.Loaded+=ButtonReady;
            foreach(var b in new[]{_btnRu,_btnEn,_btnUk,_close})b.Loaded+=(sender,args)=>{
                var key=(Button)sender;
                var lens=key.Template.FindName("lens",key) as Border;
                if(lens==null || art.Background==null)return;
                lens.Tag="art";
                lens.Background=new VisualBrush(art){AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,
                    Viewbox=key.TransformToAncestor(hero).TransformBounds(new Rect(key.RenderSize)),Opacity=.43};
            };
            Content = new Border { Background = BgWindow, BorderBrush = BorderCol, BorderThickness = new Thickness(1),
                Child = new Viewbox { Stretch = Stretch.Uniform, Child = canvas } };
            ApplyLanguage();
            Loaded += (s, e) => {
                Reveal(titles, 0); Reveal(card, 80); Reveal(footer, 175);
                if (!SystemParameters.ClientAreaAnimation) return;
                var zoom = new ScaleTransform();
                art.RenderTransform = zoom;
                var glide = new DoubleAnimation(1.10, 1, TimeSpan.FromMilliseconds(1800)) {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
                zoom.BeginAnimation(ScaleTransform.ScaleXProperty, glide);
                zoom.BeginAnimation(ScaleTransform.ScaleYProperty, glide);
            };
        }

        private Button _close;
        private TextBlock _browseLabel;

        private void SetLanguageButton(Button button, bool selected)
        {
            button.Background = selected ? Hex("#732536") : BgBar;
            button.Foreground = selected ? TextMain : TextSub;
        }

        private void ApplyLanguage()
        {
            _tbTitle.Text = T("tb");
            _versionLabel.Text = T("version");
            _heroSub.Text = T("hero_sub");
            _lblDir.Text = T("dir_lbl");
            _browseLabel.Text = T("browse");
            _chkDesktop.Content = T("shortcut");
            _chkLaunch.Content = T("launch");
            _close.ToolTip = T("close");
            System.Windows.Automation.AutomationProperties.SetName(_close, T("close"));
            System.Windows.Automation.AutomationProperties.SetName(_btnBrowse, T("browse"));
            System.Windows.Automation.AutomationProperties.SetName(_pathBox, T("dir_lbl"));
            SetLanguageButton(_btnRu, _lang == "ru");
            SetLanguageButton(_btnEn, _lang == "en");
            SetLanguageButton(_btnUk, _lang == "uk");
            UpdateState();
        }

        private void UpdateState()
        {
            bool busy = _stage == Stage.Extracting;
            bool finished = _stage == Stage.Installed || _stage == Stage.LaunchFailed;
            bool failed = _stage == Stage.Failed || _stage == Stage.LaunchFailed;
            _btnBrowse.IsEnabled = _pathBox.IsEnabled = _chkDesktop.IsEnabled = _chkLaunch.IsEnabled = !busy && !finished;
            _btnInstall.IsEnabled = !busy && (finished || !string.IsNullOrWhiteSpace(_pathBox.Text));
            string before = _status.Text;
            _status.Text = T(busy ? "extract" : _stage == Stage.LaunchFailed ? "launch_err" : failed ? "err" : finished ? "done" : "ready");
            if (IsLoaded && before != _status.Text) { Reveal(_status, 0); Reveal(_buttonLabel, 30); }
            _dot.Background = failed ? Hex("#FF838F") : busy ? SunsetGrad : AccentGreen;
            _detailLabel.Visibility = string.IsNullOrEmpty(_detail) ? Visibility.Collapsed : Visibility.Visible;
            _detailLabel.Text = _detail;
            _detailLabel.ToolTip = _detail;
            _prog.Foreground = failed ? Hex("#FF838F") : finished ? AccentGreen : SunsetGrad;
            _buttonLabel.Text = busy ? _percent.ToString() + "%" : T(finished ? "done_btn" : failed ? "retry" : "install");
            _actionIcon.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            _buttonLabel.Margin = new Thickness(busy ? 0 : 10, 0, 0, 0);
            if (finished) _actionIcon.Data = Geometry.Parse("M0 8L6 14L17 1");
            System.Windows.Automation.AutomationProperties.SetName(_btnInstall, _buttonLabel.Text);
        }

        private void SaveChosenLanguageToLauncherConfig()
        {
            try
            {
                string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ReVIved-Radmin");
                Directory.CreateDirectory(dataDir);
                string cfgPath = Path.Combine(dataDir, "launcher-config.json");
                if (!File.Exists(cfgPath))
                    File.WriteAllText(cfgPath, "{\"Language\":\"" + _lang + "\"}", new UTF8Encoding(false));
            }
            catch { }
        }

        private void StartInstall()
        {
            string targetDir = (_pathBox.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(targetDir)) return;
            bool makeShortcut = _chkDesktop.IsChecked == true;
            bool launchAfter = _chkLaunch.IsChecked == true;

            _stage = Stage.Extracting;
            Progress(0);
            _detail = "";
            UpdateState();
            SaveChosenLanguageToLauncherConfig();

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ExtractPayload(targetDir, (pct, msg) =>
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            Progress(pct);
                            _detail = msg;
                            UpdateState();
                        }));
                    });
                    if (makeShortcut) CreateDesktopShortcut(Path.Combine(targetDir, "VIsion.exe"));
                    Thread.Sleep(400);

                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Progress(100);
                        _stage = Stage.Installed;
                        _detail = "";
                        UpdateState();
                        if (launchAfter)
                        {
                            string exePath = Path.Combine(targetDir, "VIsion.exe");
                            try
                            {
                                Process.Start(new ProcessStartInfo
                                {
                                    FileName = exePath,
                                    WorkingDirectory = targetDir,
                                    UseShellExecute = true
                                });
                                Close();
                            }
                            catch (Exception launchEx)
                            {
                                _stage = Stage.LaunchFailed;
                                _detail = launchEx.Message;
                                UpdateState();
                            }
                        }
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _stage = Stage.Failed;
                        _detail = ex.Message;
                        UpdateState();
                    }));
                }
            });
        }

        public static void ExtractPayload(string targetDir, Action<int, string> onProgress)
        {
            foreach (string pname in new[] { "VIsion", "ReVIved-Radmin-Launcher", "revived-server" })
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName(pname))
                    {
                        try { p.Kill(); p.WaitForExit(2000); } catch { }
                    }
                }
                catch { }
            }
            Thread.Sleep(350);
            Directory.CreateDirectory(targetDir);

            using (var resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (resStream == null) throw new Exception("payload.zip missing.");
                using (var archive = new ZipArchive(resStream, ZipArchiveMode.Read))
                {
                    int total = Math.Max(1, archive.Entries.Count);
                    int done = 0;
                    foreach (var entry in archive.Entries)
                    {
                        done++;
                        string rel = entry.FullName.Replace('/', '\\').TrimStart('\\');
                        if (string.IsNullOrEmpty(rel)) continue;
                        string dest = Path.Combine(targetDir, rel);
                        if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                        {
                            Directory.CreateDirectory(dest);
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            using (var es = entry.Open())
                            using (var fs = File.Create(dest))
                            {
                                es.CopyTo(fs);
                            }
                        }
                        if (onProgress != null) onProgress((int)(done * 100.0 / total), rel);
                    }
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static void CreateDesktopShortcut(string exePath)
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnkPath = Path.Combine(desktop, "VIsion.lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic sc = shell.CreateShortcut(lnkPath);
                sc.TargetPath = exePath;
                sc.WorkingDirectory = Path.GetDirectoryName(exePath);
                sc.IconLocation = exePath + ",0";
                sc.Description = "GTA VI • VIsion";
                sc.Save();
                // Refresh Explorer icon cache so the new exe icon shows immediately
                try { SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero); } catch { }
                try { Process.Start(new ProcessStartInfo { FileName = "ie4uinit.exe", Arguments = "-show", UseShellExecute = false, CreateNoWindow = true }); } catch { }
            }
            catch { }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool silent = false;
            string dir = "";
            foreach (string a in args)
            {
                if (string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase))
                    silent = true;
                else if (a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase))
                    dir = a.Substring(5).Trim('"');
            }

            if (silent && !string.IsNullOrWhiteSpace(dir))
            {
                try
                {
                    Thread.Sleep(700);
                    SetupWindow.ExtractPayload(dir, null);
                    Thread.Sleep(400);
                    string exe = Path.Combine(dir, "VIsion.exe");
                    if (File.Exists(exe))
                    {
                        try
                        {
                            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "VIsion.lnk");
                            if (File.Exists(lnk)) SetupWindow.CreateDesktopShortcut(exe);
                        }
                        catch { }
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = exe,
                            WorkingDirectory = dir,
                            UseShellExecute = true
                        });
                    }
                }
                catch { }
                return;
            }

            var app = new Application();
            app.Run(new SetupWindow());
        }
    }
}
