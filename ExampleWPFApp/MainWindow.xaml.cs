using Lib.Auth;
using Lib.Clients;
using Lib.Clients.Chat;
using Lib.Clients.Files;
using Lib.Clients.Models;
using Lib.Clients.Monitoring;
using Lib.Dtos.Chat;
using Lib.Dtos.Chat.Messages;
using Lib.Dtos.Monitoring;
using Lib.Enums;
using Lib.Extensions;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;


namespace ExampleWPFApp
{
    public partial class MainWindow : Window
    {
        private const string BaseUrl = "https://gigachat.devices.sberbank.ru/api/v1/";

        private IGigaChatClient? _client;
        private readonly List<MessageBase> _history = new();
        private readonly ObservableCollection<ChatMessage> _messages = new();
        private readonly ObservableCollection<ChatMessage> _balance = new();
        private string _currentModel = "GigaChat";

        public MainWindow()
        {
            InitializeComponent();
            MessagesList.ItemsSource = _messages;
            BalanceList.ItemsSource = _balance;
        }

        // === НАВИГАЦИЯ ===
        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (ChatView == null) return; // Инициализация еще не завершена

            SettingsView.Visibility = Visibility.Collapsed;
            ChatView.Visibility = Visibility.Collapsed;
            ModelsView.Visibility = Visibility.Collapsed;
            FilesView.Visibility = Visibility.Collapsed;
            BalanceView.Visibility = Visibility.Collapsed;

            if (NavSettings.IsChecked == true) SettingsView.Visibility = Visibility.Visible;
            else if (NavChat.IsChecked == true) ChatView.Visibility = Visibility.Visible;
            else if (NavModels.IsChecked == true) ModelsView.Visibility = Visibility.Visible;
            else if (NavFiles.IsChecked == true) FilesView.Visibility = Visibility.Visible;
            else if (NavBalance.IsChecked == true) BalanceView.Visibility = Visibility.Visible;
        }

        // === ПОДКЛЮЧЕНИЕ ===
        private async void Connect_Click(object sender, RoutedEventArgs e)
        {
            var authKey = AuthKeyBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(authKey))
            {
                StatusMessage.Text = "✘ Введите Authorization Key";
                StatusMessage.Foreground = (SolidColorBrush)FindResource("ErrorBrush");
                return;
            }

            var scope = ScopeBox.SelectedIndex switch
            {
                1 => ApiScope.GIGACHAT_API_B2B,
                2 => ApiScope.GIGACHAT_API_CORP,
                _ => ApiScope.GIGACHAT_API_PERS
            };

            try
            {
                StatusMessage.Text = "Подключение...";
                StatusMessage.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");

                var insecureHandler = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                };

                var authHttp = new HttpClient(insecureHandler);
                var authService = new GigaChatAuthService(authHttp, authKey, scope);
                var tokenHandler = new BearerTokenHandler(authService) { InnerHandler = insecureHandler };
                var http = new HttpClient(tokenHandler) { BaseAddress = new Uri(BaseUrl) };

                _client = new GigaChatClient(
                    new ChatClient(http),
                    new FilesClient(http),
                    new ModelsClient(http),
                    new MonitoringClient(http)
                );

                // Проверка соединения
                var models = await _client.Models.GetModelsAsync();
                var chatModels = models.Data?.Where(m => m.Type == "chat" && !string.IsNullOrEmpty(m.Id)).ToList();

                ModelSelector.Items.Clear();
                if (chatModels != null)
                {
                    foreach (var m in chatModels)
                        ModelSelector.Items.Add(m.Id);
                    if (chatModels.Any())
                    {
                        ModelSelector.SelectedIndex = 0;
                        _currentModel = chatModels[0].Id!;
                    }
                }

                StatusText.Text = "● Подключено";
                StatusText.Foreground = (SolidColorBrush)FindResource("SuccessBrush");
                ModelText.Text = $"Модель: {_currentModel}";
                StatusMessage.Text = "✔ Подключение успешно";
                StatusMessage.Foreground = (SolidColorBrush)FindResource("SuccessBrush");

                NavChat.IsChecked = true;
            }
            catch (Exception ex)
            {
                StatusText.Text = "○ Не подключено";
                StatusText.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                StatusMessage.Text = $"✘ Ошибка: {ex.Message}";
                StatusMessage.Foreground = (SolidColorBrush)FindResource("ErrorBrush");
            }
        }

        // === ЧАТ ===
        private async void Send_Click(object sender, RoutedEventArgs e)
        {
            await SendMessageAsync();
        }

        private void InputBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                _ = SendMessageAsync();
            }
        }

        private async Task SendMessageAsync()
        {
            if (_client == null)
            {
                MessageBox.Show("Сначала подключитесь в настройках.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var input = InputBox.Text.Trim();
            if (string.IsNullOrEmpty(input)) return;

            InputBox.Text = string.Empty;
            _messages.Add(new ChatMessage
            {
                Content = input,
                IsUser = true,
                Background = (SolidColorBrush)FindResource("PrimaryBrush"),
                Alignment = HorizontalAlignment.Right
            });
            _history.Add(new UserMessage { Content = input });
            ScrollToBottom();

            try
            {
                var request = new ChatCompletionRequest
                {
                    Model = _currentModel,
                    Messages = _history,
                    Temperature = 0.7f
                };

                var response = await _client.Chat.CreateCompletionAsync(request);
                var choice = response.Choices?.FirstOrDefault();
                var reply = choice?.Message?.Content ?? "[пустой ответ]";

                _messages.Add(new ChatMessage
                {
                    Content = reply,
                    IsUser = false,
                    Background = (SolidColorBrush)FindResource("SurfaceLightBrush"),
                    Alignment = HorizontalAlignment.Left
                });

                if (choice?.Message != null)
                {
                    _history.Add(new AssistantMessage
                    {
                        Content = choice.Message.Content ?? string.Empty,
                        FunctionsStateId = choice.Message.FunctionsStateId
                    });
                }
                ScrollToBottom();
            }
            catch (Exception ex)
            {
                _messages.Add(new ChatMessage
                {
                    Content = $"Ошибка: {ex.Message}",
                    IsUser = false,
                    Background = (SolidColorBrush)FindResource("ErrorBrush"),
                    Alignment = HorizontalAlignment.Left
                });
                if (_history.Count > 0 && _history[^1] is UserMessage)
                    _history.RemoveAt(_history.Count - 1);
                ScrollToBottom();
            }
        }

        private void ClearChat_Click(object sender, RoutedEventArgs e)
        {
            _messages.Clear();
            _history.Clear();
        }

        private void ScrollToBottom()
        {
            ChatScroller.ScrollToEnd();
        }

        // === МОДЕЛИ ===
        private async void RefreshModels_Click(object sender, RoutedEventArgs e)
        {
            if (_client == null) return;
            try
            {
                var models = await _client.Models.GetModelsAsync();
                ModelsList.ItemsSource = models.Data?.Where(m => !string.IsNullOrEmpty(m.Id)).ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // === ФАЙЛЫ ===
        private async void RefreshFiles_Click(object sender, RoutedEventArgs e)
        {
            if (_client == null) return;
            try
            {
                var files = await _client.Files.GetFilesAsync();
                FilesList.ItemsSource = files.Data;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void UploadFile_Click(object sender, RoutedEventArgs e)
        {
            if (_client == null) return;
            var dialog = new OpenFileDialog();
            if (dialog.ShowDialog() != true) return;

            try
            {
                await _client.Files.UploadFileAsync(File.OpenRead(dialog.FileName), System.IO.Path.GetFileName(dialog.FileName));
                await RefreshFilesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void DeleteFile_Click(object sender, RoutedEventArgs e)
        {
            if (_client == null) return;
            if (sender is not Button btn || btn.Tag is not string fileId) return;

            try
            {
                await _client.Files.DeleteFileAsync(fileId);
                await RefreshFilesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task RefreshFilesAsync()
        {
            if (_client == null) return;
            var files = await _client.Files.GetFilesAsync();
            FilesList.ItemsSource = files.Data;
        }

        // === БАЛАНС ===
        private async void RefreshBalance_Click(object sender, RoutedEventArgs e)
        {
            if (_client == null) return;
            try
            {
                var balance = await _client.Monitoring.GetBalanceAsync();
                _balance.Clear();

                BalanceInfo.Text = "Данные актуальны на момент запроса";
                BalanceInfo.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
            }
            catch (Exception ex)
            {
                BalanceInfo.Text = $"Ошибка: {ex.Message}";
                BalanceInfo.Foreground = (SolidColorBrush)FindResource("ErrorBrush");
            }
        }
    }

    // === МОДЕЛИ ДАННЫХ ===
    public class ChatMessage
    {
        public string Content { get; set; } = string.Empty;
        public bool IsUser { get; set; }
        public SolidColorBrush Background { get; set; } = Brushes.Gray;
        public HorizontalAlignment Alignment { get; set; } = HorizontalAlignment.Left;
    }
}