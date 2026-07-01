using Lib.Auth;
using Lib.Clients.Chat;
using Lib.Clients.Files;
using Lib.Clients.Models;
using Lib.Clients.Monitoring;
using Lib.Dtos.Auth;
using Lib.Dtos.Chat;
using Lib.Dtos.Chat.Messages;
using Lib.Dtos.Monitoring;
using Lib.Enums;
using Lib.Exceptions;
using Lib.Extensions;
using System.Net;
using System.Text;
using System.Text.Json;

namespace NUnit3Tests
{
    #region Helpers

    public class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _sendAsync;

        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastContent { get; private set; }

        public MockHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
        {
            _sendAsync = sendAsync;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            if (request.Content != null)
                LastContent = await request.Content.ReadAsStringAsync(cancellationToken);
            return await _sendAsync(request, cancellationToken);
        }

        public static MockHttpMessageHandler Create(HttpStatusCode statusCode, string content)
        {
            return new MockHttpMessageHandler((req, ct) =>
            {
                var response = new HttpResponseMessage(statusCode)
                {
                    Content = new StringContent(content, Encoding.UTF8, "application/json")
                };
                return Task.FromResult(response);
            });
        }
    }

    #endregion

    #region Auth Tests

    [TestFixture]
    public class GigaChatAuthServiceTests
    {
        [Test]
        public async Task GetTokenAsync_Success_ReturnsTokenResponse()
        {
            var expected = new TokenResponse { AccessToken = "test_token", ExpiresAt = 1700000000000 };
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, JsonSerializer.Serialize(expected));
            var client = new HttpClient(handler);
            var service = new GigaChatAuthService(client, "auth_key", ApiScope.GIGACHAT_API_PERS);

            var result = await service.GetTokenAsync();

            Assert.That(result, Is.Not.Null);
            Assert.That(result.AccessToken, Is.EqualTo("test_token"));
            Assert.That(result.ExpiresAt, Is.EqualTo(1700000000000));
        }

        [Test]
        public void GetTokenAsync_Unauthorized_ThrowsGigaChatApiException()
        {
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.Unauthorized, "{\"code\":6,\"message\":\"credentials doesn't match db data\"}");
            var client = new HttpClient(handler);
            var service = new GigaChatAuthService(client, "invalid_key", ApiScope.GIGACHAT_API_PERS);

            var ex = Assert.ThrowsAsync<GigaChatApiException>(async () => await service.GetTokenAsync());
            Assert.That(ex!.StatusCode, Is.EqualTo(401));
            Assert.That(ex.ErrorCode, Is.EqualTo("6"));
        }

        [Test]
        public async Task GetTokenAsync_SendsCorrectHeaders()
        {
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, "{\"access_token\":\"t\",\"expires_at\":1}");
            var client = new HttpClient(handler);
            var service = new GigaChatAuthService(client, "my_key", ApiScope.GIGACHAT_API_B2B);

            await service.GetTokenAsync();

            Assert.That(handler.LastRequest, Is.Not.Null);
            Assert.That(handler.LastRequest!.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(handler.LastRequest.Headers.Authorization!.Scheme, Is.EqualTo("Basic"));
            Assert.That(handler.LastRequest.Headers.Authorization.Parameter, Is.EqualTo("my_key"));
            Assert.That(handler.LastRequest.Headers.Contains("RqUID"), Is.True);
            Assert.That(handler.LastContent, Does.Contain("GIGACHAT_API_B2B"));
        }
    }

    #endregion

    #region BearerTokenHandler Tests

    [TestFixture]
    public class BearerTokenHandlerTests
    {
        [Test]
        public async Task SendAsync_AddsBearerTokenToRequest()
        {
            var mockAuth = new TestAuthService("mock_token", DateTimeOffset.UtcNow.AddHours(1));
            var inner = new MockHttpMessageHandler((req, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
            var handler = new BearerTokenHandler(mockAuth) { InnerHandler = inner };
            var client = new HttpClient(handler);

            await client.GetAsync("https://test.api/models");

            Assert.That(inner.LastRequest!.Headers.Authorization!.Scheme, Is.EqualTo("Bearer"));
            Assert.That(inner.LastRequest.Headers.Authorization.Parameter, Is.EqualTo("mock_token"));
        }

        [Test]
        public async Task SendAsync_RefreshesTokenWhenExpired()
        {
            var mockAuth = new TestAuthService("initial_token", DateTimeOffset.UtcNow.AddHours(1));
            var callCount = 0;

            mockAuth.OnGetToken = () =>
            {
                callCount++;
                // Каждый возвращаемый токен имеет срок действия всего 100 мс
                // Это гарантирует, что ко времени второго запроса он уже истечёт
                return new TokenResponse
                {
                    AccessToken = $"token_{callCount}",
                    ExpiresAt = DateTimeOffset.UtcNow.AddMilliseconds(100).ToUnixTimeMilliseconds()
                };
            };

            var inner = new MockHttpMessageHandler((req, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
            var handler = new BearerTokenHandler(mockAuth) { InnerHandler = inner };
            var client = new HttpClient(handler);

            // Первый запрос — токен истёк, происходит обновление
            await client.GetAsync("https://test.api/1");

            // Ждём, чтобы токен точно истёк
            await Task.Delay(200);

            // Второй запрос — токен снова истёк, происходит повторное обновление
            await client.GetAsync("https://test.api/2");

            Assert.That(callCount, Is.GreaterThanOrEqualTo(2));
        }

        private class TestAuthService : IGigaChatAuthService
        {
            public Func<TokenResponse>? OnGetToken { get; set; }
            private readonly string _token;
            private readonly DateTimeOffset _expires;

            public TestAuthService(string token, DateTimeOffset expires)
            {
                _token = token;
                _expires = expires;
            }

            public Task<TokenResponse> GetTokenAsync()
            {
                if (OnGetToken != null)
                    return Task.FromResult(OnGetToken());
                return Task.FromResult(new TokenResponse { AccessToken = _token, ExpiresAt = _expires.ToUnixTimeMilliseconds() });
            }
        }
    }

    #endregion

    #region ChatClient Tests

    [TestFixture]
    public class ChatClientTests
    {
        [Test]
        public async Task CreateCompletionAsync_Success_DeserializesResponse()
        {
            var json = @"{
                ""choices"":[{
                    ""message"":{""role"":""assistant"",""content"":""Привет!""},
                    ""index"":0,
                    ""finish_reason"":""stop""
                }],
                ""created"":1678878333,
                ""model"":""GigaChat:2.0.28.2"",
                ""object"":""chat.completion"",
                ""usage"":{""prompt_tokens"":10,""completion_tokens"":5,""total_tokens"":15,""precached_prompt_tokens"":2}
            }";
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, json);
            var client = new ChatClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            var request = new ChatCompletionRequest
            {
                Model = "GigaChat",
                Messages = new List<MessageBase> { new UserMessage { Content = "Hello" } }
            };

            var result = await client.CreateCompletionAsync(request);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Model, Is.EqualTo("GigaChat:2.0.28.2"));
            Assert.That(result.Choices!.Count, Is.EqualTo(1));
            Assert.That(result.Choices[0].Message!.Content, Is.EqualTo("Привет!"));
            Assert.That(result.Usage!.TotalTokens, Is.EqualTo(15));
            Assert.That(result.Usage.PrecachedPromptTokens, Is.EqualTo(2));
        }

        [Test]
        public async Task CreateCompletionAsync_SendsCorrectPayload()
        {
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK,
                @"{""choices"":[],""created"":0,""model"":"""",""object"":"""",""usage"":{""prompt_tokens"":0,""completion_tokens"":0,""total_tokens"":0}}");
            var client = new ChatClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            var request = new ChatCompletionRequest
            {
                Model = "GigaChat-Pro",
                Messages = new List<MessageBase> { new UserMessage { Content = "Test" } },
                Temperature = 0.7f,
                MaxTokens = 100
            };

            await client.CreateCompletionAsync(request);

            Assert.That(handler.LastContent, Does.Contain("\"model\":\"GigaChat-Pro\""));
            Assert.That(handler.LastContent, Does.Contain("\"temperature\":0.7"));
            Assert.That(handler.LastContent, Does.Contain("\"max_tokens\":100"));
        }

        [Test]
        public async Task CreateCompletionAsync_WithFunctionCall_DeserializesCorrectly()
        {
            var json = @"{
                ""choices"":[{
                    ""message"":{
                        ""role"":""assistant"",
                        ""content"":"""",
                        ""function_call"":{""name"":""get_weather"",""arguments"":""{\""location\"":\""Moscow\""}""},
                        ""functions_state_id"":""state-123""
                    },
                    ""index"":0,
                    ""finish_reason"":""function_call""
                }],
                ""created"":0,""model"":""GigaChat"",""object"":""chat.completion"",
                ""usage"":{""prompt_tokens"":0,""completion_tokens"":0,""total_tokens"":0}
            }";
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, json);
            var client = new ChatClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            var result = await client.CreateCompletionAsync(new ChatCompletionRequest
            {
                Model = "GigaChat",
                Messages = new List<MessageBase> { new UserMessage { Content = "Weather?" } }
            });

            var msg = result.Choices![0].Message!;
            Assert.That(msg.FunctionCall, Is.Not.Null);
            Assert.That(msg.FunctionCall!.Name, Is.EqualTo("get_weather"));
            Assert.That(msg.FunctionsStateId, Is.EqualTo("state-123"));
            Assert.That(result.Choices[0].FinishReason, Is.EqualTo("function_call"));
        }
    }

    #endregion

    #region ModelsClient Tests

    [TestFixture]
    public class ModelsClientTests
    {
        [Test]
        public async Task GetModelsAsync_Success_ReturnsModelsList()
        {
            var json = @"{""data"":[
                {""id"":""GigaChat"",""object"":""model"",""owned_by"":""salutedevices"",""type"":""chat""},
                {""id"":""Embeddings"",""object"":""model"",""owned_by"":""salutedevices"",""type"":""embedder""}
            ],""object"":""list""}";
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, json);
            var client = new ModelsClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            var result = await client.GetModelsAsync();

            Assert.That(result.Data!.Count, Is.EqualTo(2));
            Assert.That(result.Data[0].Id, Is.EqualTo("GigaChat"));
            Assert.That(result.Data[0].Type, Is.EqualTo("chat"));
            Assert.That(result.Data[1].Type, Is.EqualTo("embedder"));
        }
    }

    #endregion

    #region FilesClient Tests

    [TestFixture]
    public class FilesClientTests
    {
        [Test]
        public async Task GetFilesAsync_Success_ReturnsFilesList()
        {
            var json = @"{""data"":[
                {""id"":""file-1"",""bytes"":1024,""created_at"":1700000000,""filename"":""test.txt"",""object"":""file"",""purpose"":""general"",""access_policy"":""private""}
            ]}";
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, json);
            var client = new FilesClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            var result = await client.GetFilesAsync();

            Assert.That(result.Data!.Count, Is.EqualTo(1));
            Assert.That(result.Data[0].Id, Is.EqualTo("file-1"));
            Assert.That(result.Data[0].Filename, Is.EqualTo("test.txt"));
            Assert.That(result.Data[0].Bytes, Is.EqualTo(1024));
        }

        [Test]
        public async Task UploadFileAsync_Success_ReturnsFileObject()
        {
            var json = @"{""id"":""new-file"",""bytes"":100,""created_at"":1700000000,""filename"":""upload.txt"",""object"":""file"",""purpose"":""general"",""access_policy"":""private""}";
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, json);
            var client = new FilesClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("test content"));
            var result = await client.UploadFileAsync(stream, "upload.txt");

            Assert.That(result.Id, Is.EqualTo("new-file"));
            Assert.That(result.Filename, Is.EqualTo("upload.txt"));
        }

        [Test]
        public async Task DeleteFileAsync_Success_CompletesWithoutError()
        {
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, "{}");
            var client = new FilesClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            Assert.DoesNotThrowAsync(async () => await client.DeleteFileAsync("file-123"));
        }
    }

    #endregion

    #region MonitoringClient Tests

    [TestFixture]
    public class MonitoringClientTests
    {
        [Test]
        public async Task GetBalanceAsync_Success_ReturnsBalance()
        {
            var json = @"{""balance"":[
                {""usage"":""GigaChat"",""value"":100000},
                {""usage"":""GigaChat-Pro"",""value"":50000}
            ]}";
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.OK, json);
            var client = new MonitoringClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            var result = await client.GetBalanceAsync();

            Assert.That(result.Balance!.Count, Is.EqualTo(2));
            Assert.That(result.Balance[0].Usage, Is.EqualTo("GigaChat"));
            Assert.That(result.Balance[0].Value, Is.EqualTo(100000));
            Assert.That(result.Balance[1].Usage, Is.EqualTo("GigaChat-Pro"));
        }

        [Test]
        public void GetBalanceAsync_Forbidden_ThrowsException()
        {
            var handler = MockHttpMessageHandler.Create(HttpStatusCode.Forbidden, "{\"status\":403,\"message\":\"Permission denied\"}");
            var client = new MonitoringClient(new HttpClient(handler) { BaseAddress = new Uri("https://test.api/") });

            Assert.ThrowsAsync<HttpRequestException>(async () => await client.GetBalanceAsync());
        }
    }

    #endregion

    #region DTO Serialization Tests

    [TestFixture]
    public class DtoSerializationTests
    {
        [Test]
        public void UserMessage_SerializesWithCorrectRole()
        {
            var msg = new UserMessage { Content = "Hello" };
            var json = JsonSerializer.Serialize<MessageBase>(msg);
            Assert.That(json, Does.Contain("\"role\":\"user\""));
            Assert.That(json, Does.Contain("\"content\":\"Hello\""));
        }

        [Test]
        public void SystemMessage_SerializesWithCorrectRole()
        {
            var msg = new SystemMessage { Content = "You are helpful" };
            var json = JsonSerializer.Serialize<MessageBase>(msg);
            Assert.That(json, Does.Contain("\"role\":\"system\""));
        }

        [Test]
        public void AssistantMessage_SerializesWithCorrectRole()
        {
            var msg = new AssistantMessage { Content = "Hi there" };
            var json = JsonSerializer.Serialize<MessageBase>(msg);
            Assert.That(json, Does.Contain("\"role\":\"assistant\""));
        }

        [Test]
        public void MessageBase_DeserializesPolymorphically()
        {
            var json = "{\"role\":\"user\",\"content\":\"Test\"}";
            var msg = JsonSerializer.Deserialize<MessageBase>(json);
            Assert.That(msg, Is.InstanceOf<UserMessage>());
            Assert.That(msg!.Content, Is.EqualTo("Test"));
        }

        [Test]
        public void UserMessage_WithAttachments_SerializesCorrectly()
        {
            var msg = new UserMessage
            {
                Content = "See file",
                Attachments = new List<string> { "file-1", "file-2" }
            };
            var json = JsonSerializer.Serialize<MessageBase>(msg);
            Assert.That(json, Does.Contain("\"attachments\""));
            Assert.That(json, Does.Contain("file-1"));
            Assert.That(json, Does.Contain("file-2"));
        }

        [Test]
        public void ChatCompletionRequest_OmitsNullValues()
        {
            var request = new ChatCompletionRequest
            {
                Model = "GigaChat",
                Messages = new List<MessageBase> { new UserMessage { Content = "Hi" } }
            };
            var json = JsonSerializer.Serialize(request);
            Assert.That(json, Does.Not.Contain("\"temperature\""));
            Assert.That(json, Does.Not.Contain("\"max_tokens\""));
        }

        [Test]
        public void TokenResponse_DeserializesCorrectly()
        {
            var json = "{\"access_token\":\"abc123\",\"expires_at\":1700000000000}";
            var result = JsonSerializer.Deserialize<TokenResponse>(json);
            Assert.That(result!.AccessToken, Is.EqualTo("abc123"));
            Assert.That(result.ExpiresAt, Is.EqualTo(1700000000000));
        }

        [Test]
        public void BalanceResponse_DeserializesCorrectly()
        {
            var json = "{\"balance\":[{\"usage\":\"GigaChat\",\"value\":1000}]}";
            var result = JsonSerializer.Deserialize<BalanceResponse>(json);
            Assert.That(result!.Balance!.Count, Is.EqualTo(1));
            Assert.That(result.Balance[0].Value, Is.EqualTo(1000));
        }
    }

    #endregion

    #region Enums Tests

    [TestFixture]
    public class EnumsTests
    {
        [Test]
        public void ApiScope_HasCorrectValues()
        {
            Assert.That(Enum.GetNames<ApiScope>(), Has.Length.EqualTo(3));
            Assert.That(Enum.IsDefined(ApiScope.GIGACHAT_API_PERS));
            Assert.That(Enum.IsDefined(ApiScope.GIGACHAT_API_B2B));
            Assert.That(Enum.IsDefined(ApiScope.GIGACHAT_API_CORP));
        }

        [Test]
        public void FinishReason_HasExpectedValues()
        {
            Assert.That(Enum.IsDefined(FinishReason.Stop));
            Assert.That(Enum.IsDefined(FinishReason.Length));
            Assert.That(Enum.IsDefined(FinishReason.FunctionCall));
        }
    }

    #endregion

    #region Exceptions Tests

    [TestFixture]
    public class ExceptionTests
    {
        [Test]
        public void GigaChatApiException_StoresStatusCodeAndErrorCode()
        {
            var ex = new GigaChatApiException(401, "Unauthorized", "6");
            Assert.That(ex.StatusCode, Is.EqualTo(401));
            Assert.That(ex.ErrorCode, Is.EqualTo("6"));
            Assert.That(ex.Message, Is.EqualTo("Unauthorized"));
        }

        [Test]
        public void GigaChatApiException_WithoutErrorCode_IsNull()
        {
            var ex = new GigaChatApiException(500, "Internal error");
            Assert.That(ex.ErrorCode, Is.Null);
        }
    }

    #endregion

    public class LibTests
    {
        [SetUp]
        public void Setup()
        {
        }

        [Test]
        public void Test1()
        {
            Assert.Pass();
        }
    }
}