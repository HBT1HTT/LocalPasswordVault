using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LocalPasswordVault.Models;
using LocalPasswordVault.Services;

namespace LocalPasswordVault.Views
{
    public partial class EntryEditView : UserControl
    {
        private readonly EntryStore _store;
        private readonly EntryDetail? _existing;
        private bool _passwordVisible;

        public event EventHandler<long>? Saved;
        public event EventHandler? Cancelled;

        public EntryEditView(EntryStore store, EntryDetail? existing)
        {
            _store = store;
            _existing = existing;
            InitializeComponent();

            TitleText.Text = existing is null ? "新建密码条目" : "编辑密码条目";
            if (existing is not null)
            {
                NameBox.Text = existing.Name;
                UsernameBox.Text = existing.Username;
                PasswordInput.Password = existing.Password;
                ExtraBox.Text = existing.Extra;
            }
        }

        public void FocusName()
        {
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    NameBox.Focus();
                    NameBox.SelectAll();
                }),
                DispatcherPriority.Input);
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var name = NameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                ShowError("名称不能为空，请填写名称。");
                NameBox.Focus();
                return;
            }

            try
            {
                long id;
                if (_existing is null)
                {
                    id = _store.Create(name, UsernameBox.Text, CurrentPassword, ExtraBox.Text);
                    Log.Info("新建条目成功");
                }
                else
                {
                    _store.Update(_existing.Id, name, UsernameBox.Text, CurrentPassword, ExtraBox.Text);
                    id = _existing.Id;
                    Log.Info("更新条目成功");
                }

                ClearInputs();
                Saved?.Invoke(this, id);
            }
            catch (StorageException ex)
            {
                ShowError(ex.Message);
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            ClearInputs();
            Cancelled?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>闲置自动锁定时调用：清空输入框中的明文内容。</summary>
        public void ClearSensitiveState() => ClearInputs();

        /// <summary>当前有效的密码文本：可见态读 TextBox，遮挡态读 PasswordBox。</summary>
        private string CurrentPassword => _passwordVisible ? PasswordVisible.Text : PasswordInput.Password;

        private void TogglePasswordButton_Click(object sender, RoutedEventArgs e)
        {
            _passwordVisible = !_passwordVisible;
            ErrorText.Visibility = Visibility.Collapsed;

            if (_passwordVisible)
            {
                PasswordVisible.Text = PasswordInput.Password;
                PasswordInput.Visibility = Visibility.Collapsed;
                PasswordVisible.Visibility = Visibility.Visible;
                TogglePasswordButton.Content = "隐藏";
                PasswordVisible.Focus();
                PasswordVisible.CaretIndex = PasswordVisible.Text.Length;
            }
            else
            {
                PasswordInput.Password = PasswordVisible.Text;
                PasswordVisible.Text = string.Empty;
                PasswordVisible.Visibility = Visibility.Collapsed;
                PasswordInput.Visibility = Visibility.Visible;
                TogglePasswordButton.Content = "显示";
            }
        }

        private void ClearInputs()
        {
            NameBox.Text = string.Empty;
            UsernameBox.Text = string.Empty;
            PasswordInput.Password = string.Empty;
            PasswordVisible.Text = string.Empty;
            PasswordVisible.Visibility = Visibility.Collapsed;
            PasswordInput.Visibility = Visibility.Visible;
            TogglePasswordButton.Content = "显示";
            _passwordVisible = false;
            ExtraBox.Text = string.Empty;
        }

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
