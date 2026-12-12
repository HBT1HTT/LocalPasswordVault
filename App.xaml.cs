using System.Windows;
using LocalPasswordVault.Services;

namespace LocalPasswordVault
{
    public partial class App : Application
    {
        private SingleInstanceGuard? _instanceGuard;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 先注册兜底处理：单实例检查本身也可能失败，此时不应出现无提示的崩溃
            DispatcherUnhandledException += (_, args) =>
            {
                // 只记录异常类型，异常消息可能包含数据库路径等信息，不写入日志
                Log.Error("界面线程未处理异常", args.Exception);
                args.Handled = true;

                // 异常被吞掉后界面可能仍停留在已解密状态，先清空敏感内容再回到解锁页
                try
                {
                    (MainWindow as MainWindow)?.LockAfterUnexpectedError();
                }
                catch (Exception lockEx)
                {
                    Log.Error("异常后回到锁定状态失败", lockEx);
                }

                MessageBox.Show(
                    "程序出现异常，当前操作已中止，密码库已回到锁定状态。",
                    "本地密码库",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            };

            try
            {
                _instanceGuard = SingleInstanceGuard.TryAcquire();
            }
            catch (Exception ex)
            {
                // 单实例保护不可用时按“失败关闭”处理，不加载任何密码数据
                Log.Error("单实例检查失败", ex);
                MessageBox.Show(
                    "无法完成单实例检查，为避免重复打开密码库，程序将退出。",
                    "本地密码库",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown();
                return;
            }

            if (_instanceGuard is null)
            {
                Log.Info("检测到已有实例在运行");
                // 已有实例在运行：只把它的窗口切到前台，不打开新界面，也不绕过其解锁状态。
                // 激活失败（例如管道未就绪）时给出明确提示后退出。
                if (!SingleInstanceGuard.SignalExistingInstance())
                {
                    MessageBox.Show(
                        "本地密码库已经在运行。",
                        "本地密码库",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                Shutdown();
                return;
            }

            Log.Info("程序启动");
            var window = new MainWindow();
            _instanceGuard.StartActivationListener(window.ActivateFromExternalInstance);
            window.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _instanceGuard?.Dispose();
            _instanceGuard = null;
            base.OnExit(e);
        }
    }
}
