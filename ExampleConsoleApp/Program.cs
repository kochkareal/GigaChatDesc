using Lib.Auth;
using Lib.Clients.Chat;
using Lib.Clients.Models;
using Lib.Clients.Monitoring;
using Lib.Dtos.Chat;
using Lib.Dtos.Chat.Messages;
using Lib.Enums;
using Lib.Extensions;
using System.Text;
using System.Text.Json;

namespace Example;

public static class Program
{
    private const string BaseUrl = "https://gigachat.devices.sberbank.ru/api/v1/";

    public static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        // 1. Ввод Authorization Key
        Console.Write("Получите ключ: https://developers.sber.ru/studio/workspaces/ (ctrl клик)\n\n\n");
        Console.Write("Authorization Key (Base64): ");
        var authKey = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(authKey))
        {
            Console.WriteLine("Ключ не введён. Выход.");
            return;
        }

        // 2. Выбор Scope
        Console.WriteLine("\nВыберите тип доступа (scope), соответствующий вашему ключу:");
        Console.WriteLine("1. GIGACHAT_API_PERS (физические лица)");
        Console.WriteLine("2. GIGACHAT_API_B2B (юрлица, пакеты токенов)");
        Console.WriteLine("3. GIGACHAT_API_CORP (юрлица, pay-as-you-go)");

        ApiScope scope;
        while (true)
        {
            Console.Write("Введите номер (1-3): ");
            var scopeInput = Console.ReadLine();
            if (scopeInput == "1") { scope = ApiScope.GIGACHAT_API_PERS; break; }
            if (scopeInput == "2") { scope = ApiScope.GIGACHAT_API_B2B; break; }
            if (scopeInput == "3") { scope = ApiScope.GIGACHAT_API_CORP; break; }
            Console.WriteLine("Некорректный ввод.");
        }

        // Обработчик с отключённой проверкой SSL-сертификатов
        var insecureHandler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };

        // Ручная сборка HTTP-стека
        var authHttp = new HttpClient(insecureHandler);
        var authService = new GigaChatAuthService(authHttp, authKey, scope);

        var tokenHandler = new BearerTokenHandler(authService)
        {
            InnerHandler = insecureHandler
        };
        var http = new HttpClient(tokenHandler) { BaseAddress = new Uri(BaseUrl) };

        var chat = new ChatClient(http);
        var models = new ModelsClient(http);
        var monitoring = new MonitoringClient(http);

        // 3. Баланс токенов
        Console.WriteLine("\nЗагрузка баланса...");
        try
        {
            var balance = await monitoring.GetBalanceAsync();
            var json = JsonSerializer.Serialize(balance, new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine("Баланс токенов:");
            Console.WriteLine(json);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Не удалось получить баланс: " + ex.Message);
            if (scope == ApiScope.GIGACHAT_API_CORP)
            {
                Console.WriteLine("(Для pay-as-you-go этот метод недоступен, это нормально)");
            }
        }

        // 4. Выбор модели
        Console.WriteLine("\nЗагрузка списка моделей...");
        string modelId;
        try
        {
            var modelsList = await models.GetModelsAsync();
            // Фильтруем только модели для чата (исключаем embedder, aicheck)
            var availableModels = modelsList.Data?
                .Where(m => !string.IsNullOrEmpty(m.Id) && m.Type == "chat")
                .ToList() ?? new List<Lib.Dtos.Models.ModelObject>();

            if (availableModels.Count == 0)
            {
                Console.WriteLine("Список моделей пуст. Используем модель по умолчанию: GigaChat");
                modelId = "GigaChat";
            }
            else
            {
                Console.WriteLine("\nДоступные модели:");
                Console.WriteLine(new string('-', 60));
                for (var i = 0; i < availableModels.Count; i++)
                {
                    var m = availableModels[i];
                    Console.WriteLine($"  [{i + 1,2}] {m.Id,-35} (владелец: {m.OwnedBy ?? "-"})");
                }
                Console.WriteLine(new string('-', 60));

                while (true)
                {
                    Console.Write($"\nВыберите модель (1-{availableModels.Count}): ");
                    var input = Console.ReadLine();
                    if (int.TryParse(input, out var choice) && choice >= 1 && choice <= availableModels.Count)
                    {
                        modelId = availableModels[choice - 1].Id!;
                        break;
                    }
                    Console.WriteLine("Некорректный ввод. Попробуйте снова.");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Не удалось получить модели: " + ex.Message);
            modelId = "GigaChat";
            Console.WriteLine($"Используется модель по умолчанию: {modelId}");
        }

        Console.WriteLine($"\nИспользуется модель: {modelId}");
        Console.WriteLine("Начинаем диалог. Введите 'exit' для выхода.\n");

        // 5. Диалог с накоплением истории и подсчётом токенов
        var history = new List<MessageBase>();
        var totalPrompt = 0;
        var totalCompletion = 0;
        var totalTokens = 0;

        while (true)
        {
            Console.Write("Вы: ");
            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input)) continue;
            if (input.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

            history.Add(new UserMessage { Content = input });

            var request = new ChatCompletionRequest
            {
                Model = modelId,
                Messages = history,
                Temperature = 0.7f
            };

            try
            {
                var response = await chat.CreateCompletionAsync(request);
                var choice = response.Choices?.FirstOrDefault();
                var reply = choice?.Message?.Content ?? "[пустой ответ]";

                Console.WriteLine($"\nМодель: {reply}\n");

                if (response.Usage != null)
                {
                    totalPrompt += response.Usage.PromptTokens;
                    totalCompletion += response.Usage.CompletionTokens;
                    totalTokens += response.Usage.TotalTokens;

                    Console.WriteLine("--- Потрачено токенов ---");
                    Console.WriteLine($"  В запросе : {response.Usage.PromptTokens}");
                    Console.WriteLine($"  В ответе  : {response.Usage.CompletionTokens}");
                    Console.WriteLine($"  Всего     : {response.Usage.TotalTokens}");
                    Console.WriteLine($"  Накоплено : {totalTokens} (вход: {totalPrompt}, выход: {totalCompletion})");
                    Console.WriteLine();
                }

                if (choice?.Message != null)
                {
                    var assistantMsg = new Lib.Dtos.Chat.Messages.AssistantMessage
                    {
                        Content = choice.Message.Content,
                        FunctionsStateId = choice.Message.FunctionsStateId
                    };
                    history.Add(assistantMsg);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Ошибка запроса: " + ex.Message);
                history.RemoveAt(history.Count - 1);
            }
        }

        Console.WriteLine($"\nИтоговый расход токенов: {totalTokens}");
    }
}