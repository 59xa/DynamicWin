using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using LibVLCSharp.Shared;

namespace DynamicWin.Main
{
    public partial class VibranceAnnouncementWindow : Window
    {
        private const string ReleasesUrl = "https://github.com/project-vibrance/app/releases/latest";
        private const int DwmwaSystemBackdropType = 38;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmSystemBackdropTypeAcrylic = 3;
        private const int DwmSystemBackdropTypeMica = 2;
        private const int DwmWindowCornerPreferenceRound = 2;
        private LibVLC? libVlc;
        private LibVLCSharp.Shared.MediaPlayer? mediaPlayer;
        private Media? showcaseMedia;

        public VibranceAnnouncementWindow()
        {
            InitializeComponent();
            Closed += OnClosed;
            SourceInitialized += ApplyAcrylicBackdrop;
            Loaded += (_, _) => ApplyRoundedVideoRegion();
            ShowcaseVideo.SizeChanged += (_, _) => ApplyRoundedVideoRegion();
            string videoPath = Path.Combine(
                AppContext.BaseDirectory,
                "Resources",
                "videos",
                "Vibrance-2026-Showcase-DWLegacy-Compatible.mp4");
            if (File.Exists(videoPath))
            {
                try
                {
                    Core.Initialize();
                    libVlc = new LibVLC("--no-audio");
                    mediaPlayer = new LibVLCSharp.Shared.MediaPlayer(libVlc);
                    mediaPlayer.EndReached += ShowcaseVideo_EndReached;
                    mediaPlayer.EncounteredError += ShowcaseVideo_EncounteredError;
                    ShowcaseVideo.MediaPlayer = mediaPlayer;
                    showcaseMedia = new Media(libVlc, new Uri(videoPath, UriKind.Absolute));
                    Loaded += (_, _) =>
                    {
                        if (mediaPlayer?.Play(showcaseMedia) != true)
                            ShowVideoError("The showcase video could not be started.");
                    };
                }
                catch (Exception ex)
                {
                    ShowVideoError($"Could not initialize video playback: {ex.Message}");
                }
            }
            else
            {
                ShowVideoError($"Showcase video not found: {videoPath}");
            }
        }

        private void ApplyAcrylicBackdrop(object? sender, EventArgs e)
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            int roundedCorners = DwmWindowCornerPreferenceRound;
            int cornerResult = DwmSetWindowAttribute(
                handle,
                DwmwaWindowCornerPreference,
                ref roundedCorners,
                sizeof(int));
            if (cornerResult != 0)
                Debug.WriteLine($"Could not set rounded window corners (HRESULT 0x{cornerResult:X8}).");

            int acrylicBackdrop = DwmSystemBackdropTypeAcrylic;
            int backdropResult = DwmSetWindowAttribute(
                handle,
                DwmwaSystemBackdropType,
                ref acrylicBackdrop,
                sizeof(int));

            if (backdropResult != 0)
            {
                var accent = new AccentPolicy
                {
                    State = AccentState.EnableAcrylicBlurBehind,
                    Flags = 2,
                    GradientColor = unchecked((int)0xAA241D1A)
                };
                int size = Marshal.SizeOf<AccentPolicy>();
                IntPtr accentPointer = Marshal.AllocHGlobal(size);

                try
                {
                    Marshal.StructureToPtr(accent, accentPointer, false);
                    var data = new WindowCompositionAttributeData
                    {
                        Attribute = WindowCompositionAttribute.AccentPolicy,
                        Data = accentPointer,
                        SizeOfData = size
                    };

                    if (!SetWindowCompositionAttribute(handle, ref data))
                    {
                        int micaBackdrop = DwmSystemBackdropTypeMica;
                        int micaResult = DwmSetWindowAttribute(
                            handle,
                            DwmwaSystemBackdropType,
                            ref micaBackdrop,
                            sizeof(int));
                        if (micaResult != 0)
                            Debug.WriteLine($"Could not apply Acrylic or Mica backdrop (HRESULT 0x{micaResult:X8}).");
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(accentPointer);
                }
            }
        }

        private void ApplyRoundedVideoRegion()
        {
            ShowcaseVideo.ApplyTemplate();
            if (ShowcaseVideo.Template?.FindName("PART_PlayerHost", ShowcaseVideo) is not HwndHost videoHost ||
                videoHost.Handle == IntPtr.Zero)
            {
                Debug.WriteLine("Could not locate the LibVLC video host for rounded clipping.");
                return;
            }

            if (!GetClientRect(videoHost.Handle, out NativeRect clientBounds))
            {
                Debug.WriteLine("Could not read the LibVLC video host bounds for rounded clipping.");
                return;
            }

            int width = clientBounds.Right - clientBounds.Left;
            int height = clientBounds.Bottom - clientBounds.Top;
            if (width <= 0 || height <= 0)
                return;

            double dpiScale = VisualTreeHelper.GetDpi(ShowcaseVideo).DpiScaleX;
            int radius = Math.Min((int)Math.Round(11 * dpiScale), Math.Min(width, height) / 2);
            IntPtr region = CreateRoundRectRgn(0, 0, width, height, radius * 2, radius * 2);
            if (region == IntPtr.Zero)
            {
                Debug.WriteLine("Could not create the LibVLC video host's rounded region.");
                return;
            }

            if (SetWindowRgn(videoHost.Handle, region, true) == 0)
            {
                DeleteObject(region);
                Debug.WriteLine("Could not apply the LibVLC video host's rounded region.");
            }
        }

        private void ShowcaseVideo_EndReached(object? sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!IsLoaded || mediaPlayer == null || showcaseMedia == null)
                    return;

                mediaPlayer.Stop();
                if (!mediaPlayer.Play(showcaseMedia))
                    ShowVideoError("The showcase video could not be restarted.");
            }));
        }

        private void ShowcaseVideo_EncounteredError(object? sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (IsLoaded)
                    ShowVideoError("The video decoder reported a playback error.");
            }));
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            if (mediaPlayer != null)
            {
                mediaPlayer.EndReached -= ShowcaseVideo_EndReached;
                mediaPlayer.EncounteredError -= ShowcaseVideo_EncounteredError;
                mediaPlayer.Stop();
                mediaPlayer.Dispose();
            }

            showcaseMedia?.Dispose();
            libVlc?.Dispose();
        }

        private void ShowVideoError(string message)
        {
            Debug.WriteLine(message);
            VideoFallback.Text = message;
            VideoFallback.Visibility = Visibility.Visible;
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.MediaPlayPause or Key.MediaStop)
            {
                e.Handled = true;
                mediaPlayer?.Play();
            }
        }

        private void VideoOverlay_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            int scrollLines = SystemParameters.WheelScrollLines;
            if (e.Delta != 0 && scrollLines != 0)
            {
                double scrollDistance = scrollLines < 0
                    ? AnnouncementScrollViewer.ViewportHeight
                    : e.Delta / 120d * scrollLines * 20;
                AnnouncementScrollViewer.ScrollToVerticalOffset(
                    AnnouncementScrollViewer.VerticalOffset - Math.Sign(e.Delta) * scrollDistance);
            }

            e.Handled = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void DontShowAgain_Click(object sender, RoutedEventArgs e)
        {
            Utils.SaveManager.Add("vibranceAnnouncement.dismissed", true);
            Utils.SaveManager.SaveAll();
            Close();
        }

        private void InstallVibrance_Click(object sender, RoutedEventArgs e) => OpenReleasesPage();

        private void VibranceUiLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            OpenUrl(e.Uri.AbsoluteUri, "vibranceUI");
            e.Handled = true;
        }

        internal static void OpenReleasesPage()
        {
            OpenUrl(ReleasesUrl, "Vibrance releases");
        }

        private static void OpenUrl(string url, string description)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not open {description}: {ex.Message}",
                    "Vibrance",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private enum AccentState
        {
            EnableAcrylicBlurBehind = 4
        }

        private enum WindowCompositionAttribute
        {
            AccentPolicy = 19
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState State;
            public int Flags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public WindowCompositionAttribute Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowCompositionAttribute(
            IntPtr hwnd,
            ref WindowCompositionAttributeData data);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);

        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr obj);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(
            IntPtr hwnd,
            int attribute,
            ref int attributeValue,
            int attributeSize);
    }
}
