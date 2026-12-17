using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland
{
    public partial class MainWindow : Window
    {
        private bool isExpanded;
        private bool isDragging;
        private bool closed;
        private BorderlessHelper? borderlessHelper;

        private const string ICON_PLAY = "M8 5v14l11-7z";
        private const string ICON_PAUSE = "M6 19h4V5H6v14zm8-14v14h4V5h-4z";

        [DllImport("user32.dll")]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);
        const int VK_MEDIA_NEXT_TRACK = 0xB0;
        const int VK_MEDIA_PREV_TRACK = 0xB1;
        const int VK_MEDIA_PLAY_PAUSE = 0xB3;

        public MainWindow()
        {
            try
            {
                InitializeComponent();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"XAML yükleme hatası: {ex.Message}\n\nLütfen MainWindow.xaml dosyasının doğru olduğundan emin olun.",
                    "Başlatma Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
                Application.Current.Shutdown();
                return;
            }

            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            Top = 0;
            LocationChanged += (_, _) => UpdateShape();
            ProgressBar.SizeChanged += (_, _) => RenderProgress(shownPosition);
            ResetUI();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= Window_Loaded;
            borderlessHelper = new BorderlessHelper(this);
            await InitializeMediaAsync();
        }

        protected override void OnClosed(EventArgs e)
        {
            closed = true;
            borderlessHelper?.Stop();
            StopMedia();
            base.OnClosed(e);
        }

        private void UpdateShape()
        {
            bool docked = Math.Abs(Top) < 1;
            LeftWing.Visibility = RightWing.Visibility = docked ? Visibility.Visible : Visibility.Hidden;
            double radius = isExpanded ? 26 : 18;
            MainBorder.CornerRadius = docked ? new CornerRadius(0, 0, radius, radius) : new CornerRadius(radius);
            Tint.CornerRadius = MainBorder.CornerRadius;
        }

        private void StartScrollingAnimation()
        {
            // Önceki animasyonu durdur
            TextTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            TextTranslate.X = 0;
            SmallScrollingText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double textWidth = SmallScrollingText.DesiredSize.Width;
            double containerWidth = SmallInfoPanel.ActualWidth > 0 ? SmallInfoPanel.ActualWidth : 112;

            if (textWidth > containerWidth)
            {
                Canvas.SetLeft(SmallScrollingText, 0);
                DoubleAnimation anim = new DoubleAnimation
                {
                    From = 0,
                    To = -(textWidth - containerWidth),
                    Duration = TimeSpan.FromSeconds(textWidth / 30),
                    RepeatBehavior = RepeatBehavior.Forever,
                    AutoReverse = true,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                    BeginTime = TimeSpan.FromSeconds(1.5) // Gecikme biraz artırıldı
                };
                TextTranslate.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            else Canvas.SetLeft(SmallScrollingText, 0);
        }

        private void StopScrollingAnimation()
        {
            TextTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            TextTranslate.X = 0;
            Canvas.SetLeft(SmallScrollingText, 0);
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            if (!isExpanded && !isDragging) ExpandIsland();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (isExpanded && !isDragging) CollapseIsland();
        }

        private void ExpandIsland()
        {
            isExpanded = true;
            StopScrollingAnimation();
            SyncTimeline();
            RefreshLike();
            AnimateBorder(expandedContent.Width, expandedContent.Height);
            collapsedContent.Visibility = Visibility.Hidden;
            expandedContent.Visibility = Visibility.Visible;
            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200));
            expandedContent.BeginAnimation(OpacityProperty, fade);
        }

        private void CollapseIsland()
        {
            isExpanded = false;
            UpdateTimer();
            AnimateBorder(collapsedContent.Width, collapsedContent.Height);
            collapsedContent.Visibility = Visibility.Visible;
            expandedContent.Visibility = Visibility.Hidden;
            if (SmallInfoPanel.Visibility == Visibility.Visible) StartScrollingAnimation();
        }

        private void AnimateBorder(double targetW, double targetH)
        {
            UpdateShape();
            DoubleAnimation wAnim = new DoubleAnimation(targetW, TimeSpan.FromMilliseconds(250))
            { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } };
            DoubleAnimation hAnim = new DoubleAnimation(targetH, TimeSpan.FromMilliseconds(250))
            { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } };
            MainBorder.BeginAnimation(WidthProperty, wAnim);
            MainBorder.BeginAnimation(HeightProperty, hAnim);
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                if (isAdjustingProgress) return;
                isDragging = true;
                try { DragMove(); if (Math.Abs(Top) < 12) Top = 0; }
                catch (InvalidOperationException ex) { Trace.TraceWarning("DragMove: {0}", ex); }
                finally { isDragging = false; }
            }
            if (e.ChangedButton == MouseButton.Right) this.Close();
        }

        private void Window_MouseUp(object sender, MouseButtonEventArgs e)
        {
            isDragging = false;
        }

        private void SimulateKey(byte vk)
        {
            keybd_event(vk, 0, 1, 0);
            keybd_event(vk, 0, 1 | 2, 0);
        }

        private void BtnPrev_Click(object sender, RoutedEventArgs e) => SimulateKey(VK_MEDIA_PREV_TRACK);
        private void BtnNext_Click(object sender, RoutedEventArgs e) => SimulateKey(VK_MEDIA_NEXT_TRACK);
        private void BtnPlayPause_Click(object sender, RoutedEventArgs e) => SimulateKey(VK_MEDIA_PLAY_PAUSE);
    }
}
