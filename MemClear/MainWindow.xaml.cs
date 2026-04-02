using System;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MemClear
{
    public partial class MainWindow : Window
    {
        private DispatcherTimer? _timerStandby;
        private DispatcherTimer? _timerModified;
        private DispatcherTimer? _timerWorkingSets;
        private DispatcherTimer? _timerSystemWS;

        public MainWindow()
        {
            InitializeComponent();
            CheckAdminPrivileges();
            WireEvents();
        }

        private void WireEvents()
        {
            btnClearStandby.Click += btnClearStandby_Click;
            btnClearModified.Click += btnClearModified_Click;
            btnClearWorkingSets.Click += btnClearWorkingSets_Click;
            btnClearSystemWS.Click += btnClearSystemWS_Click;

            btnToggleStandby.Checked += (s, e) => StartTimer(ref _timerStandby, txtIntervalStandby, btnToggleStandby, txtStatusStandby, NativeMemoryManager.ClearStandbyList);
            btnToggleStandby.Unchecked += (s, e) => StopTimer(ref _timerStandby, btnToggleStandby, txtStatusStandby);

            btnToggleModified.Checked += (s, e) => StartTimer(ref _timerModified, txtIntervalModified, btnToggleModified, txtStatusModified, NativeMemoryManager.ClearModifiedPageList);
            btnToggleModified.Unchecked += (s, e) => StopTimer(ref _timerModified, btnToggleModified, txtStatusModified);

            btnToggleWorkingSets.Checked += (s, e) => StartTimer(ref _timerWorkingSets, txtIntervalWorkingSets, btnToggleWorkingSets, txtStatusWorkingSets, NativeMemoryManager.ClearWorkingSets);
            btnToggleWorkingSets.Unchecked += (s, e) => StopTimer(ref _timerWorkingSets, btnToggleWorkingSets, txtStatusWorkingSets);

            btnToggleSystemWS.Checked += (s, e) => StartTimer(ref _timerSystemWS, txtIntervalSystemWS, btnToggleSystemWS, txtStatusSystemWS, NativeMemoryManager.ClearSystemWorkingSet);
            btnToggleSystemWS.Unchecked += (s, e) => StopTimer(ref _timerSystemWS, btnToggleSystemWS, txtStatusSystemWS);
        }

        private void CheckAdminPrivileges()
        {
            var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
            {
                txtMainStatus.Text = "관리자 권한으로 실행해주세요. 일부 기능이 제한됩니다.";
                txtMainStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
            }
            else
            {
                txtMainStatus.Text = "관리자 권한 확인됨 - 준비 완료";
                txtMainStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x4C, 0xAF, 0x50));
            }
        }

        private void btnClearStandby_Click(object sender, RoutedEventArgs e)
        {
            ExecuteClear(txtStatusStandby, NativeMemoryManager.ClearStandbyList);
        }

        private void btnClearModified_Click(object sender, RoutedEventArgs e)
        {
            ExecuteClear(txtStatusModified, NativeMemoryManager.ClearModifiedPageList);
        }

        private void btnClearWorkingSets_Click(object sender, RoutedEventArgs e)
        {
            ExecuteClear(txtStatusWorkingSets, NativeMemoryManager.ClearWorkingSets);
        }

        private void btnClearSystemWS_Click(object sender, RoutedEventArgs e)
        {
            ExecuteClear(txtStatusSystemWS, NativeMemoryManager.ClearSystemWorkingSet);
        }

        private void ExecuteClear(TextBlock statusBlock, Func<(bool success, string message)> clearFunc)
        {
            var (success, message) = clearFunc();
            SetStatus(statusBlock, message, !success);
            txtMainStatus.Text = $"{DateTime.Now:HH:mm:ss} - {message}";
            txtMainStatus.Foreground = new SolidColorBrush(success
                ? Color.FromRgb(0x4C, 0xAF, 0x50)
                : Color.FromRgb(0xEF, 0x44, 0x44));
        }

        private void StartTimer(ref DispatcherTimer? timer, TextBox intervalBox, ToggleButton toggleBtn, TextBlock statusBlock, Func<(bool success, string message)> clearFunc)
        {
            if (!int.TryParse(intervalBox.Text, out int seconds) || seconds <= 0)
            {
                SetStatus(statusBlock, "유효한 주기를 입력하세요 (1 이상)", true);
                toggleBtn.IsChecked = false;
                return;
            }

            timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(seconds)
            };
            timer.Tick += (s, e) => ExecuteClear(statusBlock, clearFunc);
            timer.Start();

            SetStatus(statusBlock, $"자동 실행 시작 ({seconds}초 주기)", false);
        }

        private void StopTimer(ref DispatcherTimer? timer, ToggleButton toggleBtn, TextBlock statusBlock)
        {
            timer?.Stop();
            timer = null;
            SetStatus(statusBlock, "자동 실행 중지됨", false);
        }

        private void SetStatus(TextBlock target, string message, bool isError = false)
        {
            target.Text = $"{DateTime.Now:HH:mm:ss} - {message}";
            target.Foreground = new SolidColorBrush(isError
                ? Color.FromRgb(0xEF, 0x44, 0x44)
                : Color.FromRgb(0x90, 0x90, 0xA0));
        }
    }
}
