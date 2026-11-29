using Microsoft.Extensions.Logging;
using Moq;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.InlineQueryResults;

namespace SvsdBot.Tests
{
    [TestClass]
    public class BotHostedServiceTests
    {
        private Mock<ILogger<BotHostedService>> mockLogger;
        private Mock<ITelegramBotClient> mockBotClient;

        [TestInitialize]
        public void Setup()
        {
            this.mockLogger = new Mock<ILogger<BotHostedService>>();
            this.mockBotClient = new Mock<ITelegramBotClient>();

        }

        [TestMethod]
        public async Task StartAsync_DropsPendingUpdatesAndStopsPolling()
        {
            using var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var pollingStarted = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            mockBotClient
                .Setup(client => client.SendRequest(It.Is<DeleteWebhookRequest>(request => request.DropPendingUpdates), It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            mockBotClient
                .Setup(client => client.SendRequest(It.IsAny<GetUpdatesRequest>(), It.IsAny<CancellationToken>()))
                .Returns(async (Telegram.Bot.Requests.Abstractions.IRequest<Update[]> request, CancellationToken token) =>
                {
                    pollingStarted.SetResult(token);
                    await Task.Delay(Timeout.Infinite, token);
                    return Array.Empty<Update>();
                });

            await hostedService.StartAsync(timeout.Token);
            var pollingToken = await pollingStarted.Task.WaitAsync(timeout.Token);
            await hostedService.StopAsync(timeout.Token);

            Assert.IsTrue(pollingToken.IsCancellationRequested);
            mockBotClient.Verify(client => client.SendRequest(
                It.Is<DeleteWebhookRequest>(request => request.DropPendingUpdates),
                It.IsAny<CancellationToken>()), Times.Once);
        }

                [TestMethod]
        public async Task StopAsync_ShouldLogStoppingMessage()
        {
            // Arrange
            var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            var cancellationToken = new CancellationToken();

            // Act
            await hostedService.StopAsync(cancellationToken);

            // Assert
            mockLogger.Verify(
                x => x.Log(
                    It.Is<LogLevel>(l => l == LogLevel.Information),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Telegram Bot stopping.")),
                    It.IsAny<Exception>(),
                    It.Is<Func<It.IsAnyType, Exception, string>>((v, t) => true)),
                Times.Once);
        }

        [TestMethod]
        public async Task HandleUpdateAsync_ShouldLogReceivedMessage()
        {
            // Arrange
            var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            var update = new Update
            {
                Message = new Message
                {
                    Chat = new Chat { Id = 123 },
                    Text = "Hello",
                },
            };
            var cancellationToken = new CancellationToken();

            // Act
            await hostedService.HandleUpdateAsync(mockBotClient.Object, update, cancellationToken);

            // Assert
            mockLogger.Verify(
                x => x.Log(
                    It.Is<LogLevel>(l => l == LogLevel.Information),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Received a 'Hello' message in chat 123.")),
                    It.IsAny<Exception>(),
                    It.Is<Func<It.IsAnyType, Exception, string>>((v, t) => true)),
                Times.Once);
        }

        [TestMethod]
        public async Task HandleErrorAsync_ShouldLogErrorMessage()
        {
            // Arrange
            var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            var exception = new System.Exception("Test exception");
            var cancellationToken = new CancellationToken();

            // Act
            await hostedService.HandleErrorAsync(mockBotClient.Object, exception, cancellationToken);

            // Assert
            mockLogger.Verify(
                x => x.Log(
                    It.Is<LogLevel>(l => l == LogLevel.Error),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Error received from Telegram Bot")),
                    It.IsAny<Exception>(),
                    It.Is<Func<It.IsAnyType, Exception, string>>((v, t) => true)),
                Times.Once);
        }

        [TestMethod]
        public async Task HandleUpdateAsync_ShouldCallHandleErrorAsync_OnException()
        {
            // Arrange
            var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            var update = new Update
            {
                InlineQuery = new InlineQuery()
                {
                    Query = "Sample query",
                    Id = "Sample Id",
                },
            };
            var cancellationToken = new CancellationToken();
            var exception = new Exception("Test exception");

            mockBotClient
                .Setup(x => x.SendRequest(
                    It.IsAny<AnswerInlineQueryRequest>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(exception);

            // Act
            await hostedService.HandleUpdateAsync(mockBotClient.Object, update, cancellationToken);

            // Assert
            mockLogger.Verify(
                x => x.Log(
                    It.Is<LogLevel>(l => l == LogLevel.Error),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Error received from Telegram Bot")),
                    It.IsAny<Exception>(),
                    It.Is<Func<It.IsAnyType, Exception, string>>((v, t) => true)),
                Times.Once);
        }

        [TestMethod]
        public async Task HandleUpdateAsync_Should_Go_Normally()
        {
            // Arrange
            var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            var update = new Update
            {
                InlineQuery = new InlineQuery()
                {
                    Query = "Sample query",
                    Id = "Sample Id",
                },
            };
            var cancellationToken = new CancellationToken();
            mockBotClient.Setup(x => x.SendRequest(It.IsAny<AnswerInlineQueryRequest>(), cancellationToken)).ReturnsAsync(true);

            // Act
            await hostedService.HandleUpdateAsync(mockBotClient.Object, update, cancellationToken);

            mockBotClient.Verify(client => client.SendRequest(
                It.Is<AnswerInlineQueryRequest>(request =>
                    request.InlineQueryId == "Sample Id" &&
                    request.Results.Single() is InlineQueryResultArticle &&
                    ((InputTextMessageContent)((InlineQueryResultArticle)request.Results.Single()).InputMessageContent).MessageText ==
                        "<code>" + new BotTextGenerator().GetSwastika("Sample query") + "</code>"),
                cancellationToken), Times.Once);

            // Assert
            mockLogger.Verify(
                x => x.Log(
                    It.Is<LogLevel>(l => l == LogLevel.Error),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Error received from Telegram Bot")),
                    It.IsAny<Exception>(),
                    It.Is<Func<It.IsAnyType, Exception, string>>((v, t) => true)),
                Times.Never);
        }

        [TestMethod]
        public async Task HandleUpdateAsync_SkipsEmptyInlineQuery()
        {
            using var hostedService = new BotHostedService(mockBotClient.Object, mockLogger.Object);
            var update = new Update { InlineQuery = new InlineQuery { Id = "empty", Query = string.Empty } };

            await hostedService.HandleUpdateAsync(mockBotClient.Object, update, CancellationToken.None);

            mockBotClient.VerifyNoOtherCalls();
        }
    }
}