using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using TaskbarTidy.Native;

namespace TaskbarTidy;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly DispatcherTimer _countdownTimer;
    private CancellationTokenSource? _pendingCloseCancellation;
    private Stopwatch? _pendingStopwatch;
    private nint _ownWindowHandle;
    private string _taskbarStateText = "状態を取得しています...";
    private string _taskbarAutoHideLabel = "確認中";
    private string _operationText = "準備完了";
    private string _pendingText = "Close 操作は 2.0 秒後に実行されます。";
    private bool _isTaskbarAutoHideEnabled;
    private Visibility _closeButtonVisibility = Visibility.Visible;
    private Visibility _cancelButtonVisibility = Visibility.Collapsed;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        _countdownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50),
        };
        _countdownTimer.Tick += CountdownTimer_Tick;

        SourceInitialized += (_, _) =>
        {
            _ownWindowHandle = new WindowInteropHelper(this).Handle;
        };

        Loaded += (_, _) => RefreshTaskbarState();
        Closed += (_, _) => _pendingCloseCancellation?.Cancel();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string TaskbarStateText
    {
        get => _taskbarStateText;
        private set => SetField(ref _taskbarStateText, value);
    }

    public string TaskbarAutoHideLabel
    {
        get => _taskbarAutoHideLabel;
        private set => SetField(ref _taskbarAutoHideLabel, value);
    }

    public bool IsTaskbarAutoHideEnabled
    {
        get => _isTaskbarAutoHideEnabled;
        private set => SetField(ref _isTaskbarAutoHideEnabled, value);
    }

    public string OperationText
    {
        get => _operationText;
        private set => SetField(ref _operationText, value);
    }

    public string PendingText
    {
        get => _pendingText;
        private set => SetField(ref _pendingText, value);
    }

    public Visibility CloseButtonVisibility
    {
        get => _closeButtonVisibility;
        private set => SetField(ref _closeButtonVisibility, value);
    }

    public Visibility CancelButtonVisibility
    {
        get => _cancelButtonVisibility;
        private set => SetField(ref _cancelButtonVisibility, value);
    }

    private void RefreshTaskbarState_Click(object sender, RoutedEventArgs e) => RefreshTaskbarState();

    private void TaskbarAutoHideToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle)
        {
            return;
        }

        var requestedState = toggle.IsChecked == true;
        if (!SetTaskbarAutoHide(requestedState))
        {
            RefreshTaskbarState();
        }
    }

    private async void CloseWindows_Click(object sender, RoutedEventArgs e)
    {
        await StartDelayedCloseAsync();
    }

    private void CancelPending_Click(object sender, RoutedEventArgs e)
    {
        _pendingCloseCancellation?.Cancel();
    }

    private void RefreshTaskbarState()
    {
        try
        {
            var isEnabled = TaskbarSettings.GetAutoHide();
            IsTaskbarAutoHideEnabled = isEnabled;
            TaskbarAutoHideLabel = isEnabled ? "ON" : "OFF";
            TaskbarStateText = isEnabled
                ? "ON: タスクバーは使わないときに自動で隠れます。"
                : "OFF: タスクバーは常に表示されます。";
            OperationText = "タスクバー自動非表示状態を更新しました。";
        }
        catch (Exception ex)
        {
            TaskbarAutoHideLabel = "不明";
            TaskbarStateText = "現在: 取得できません";
            OperationText = $"タスクバー状態の取得に失敗しました: {ex.Message}";
        }
    }

    private bool SetTaskbarAutoHide(bool enabled)
    {
        try
        {
            TaskbarSettings.SetAutoHide(enabled);
            RefreshTaskbarState();
            OperationText = enabled
                ? "タスクバー自動非表示を ON にしました。"
                : "タスクバー自動非表示を OFF にしました。";
            return true;
        }
        catch (Exception ex)
        {
            OperationText = $"タスクバー設定の変更に失敗しました: {ex.Message}";
            return false;
        }
    }

    private async Task StartDelayedCloseAsync()
    {
        if (CloseButtonVisibility != Visibility.Visible)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _pendingCloseCancellation = cancellation;
        _pendingStopwatch = Stopwatch.StartNew();
        CloseButtonVisibility = Visibility.Collapsed;
        CancelButtonVisibility = Visibility.Visible;
        OperationText = "2.0 秒後にタスクバーのアプリを閉じます。";
        UpdateCountdownText();
        _countdownTimer.Start();

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellation.Token);
            _countdownTimer.Stop();
            PendingText = "実行中...";

            var result = WindowCloser.CloseNormalApplicationWindows(_ownWindowHandle);
            OperationText = $"WM_CLOSE を {result.ClosedCount} 件のタスクバーアプリウィンドウに送信しました。";
            PendingText = "Close 操作は 2.0 秒後に実行されます。";
        }
        catch (TaskCanceledException)
        {
            OperationText = "Close 操作をキャンセルしました。";
            PendingText = "Close 操作は 2.0 秒後に実行されます。";
        }
        catch (Exception ex)
        {
            OperationText = $"Close 操作に失敗しました: {ex.Message}";
        }
        finally
        {
            _countdownTimer.Stop();
            _pendingStopwatch = null;
            _pendingCloseCancellation = null;
            CloseButtonVisibility = Visibility.Visible;
            CancelButtonVisibility = Visibility.Collapsed;
        }
    }

    private void CountdownTimer_Tick(object? sender, EventArgs e)
    {
        UpdateCountdownText();
    }

    private void UpdateCountdownText()
    {
        if (_pendingStopwatch is null)
        {
            PendingText = "Close 操作は 2.0 秒後に実行されます。";
            return;
        }

        var remaining = Math.Max(0, 2.0 - _pendingStopwatch.Elapsed.TotalSeconds);
        PendingText = $"実行まで {remaining:0.0} 秒";
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
