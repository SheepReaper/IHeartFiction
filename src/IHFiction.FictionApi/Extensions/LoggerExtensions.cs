namespace IHFiction.FictionApi.Extensions;

internal static partial class LoggerExtensions
{
    extension(ILogger logger)
    {
        public void ValidationError(string message)
        {
            LogValidationError(logger, message);
        }

    }

    [LoggerMessage(
    EventId = 400,
    Level = LogLevel.Information,
    Message = "A request validation error occurred: {Message}")]
    private static partial void LogValidationError(ILogger logger, string message);

}
