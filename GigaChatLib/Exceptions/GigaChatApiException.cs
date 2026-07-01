namespace Lib.Exceptions
{
    public class GigaChatApiException : Exception
    {
        public int StatusCode { get; }
        public string ErrorCode { get; }

        public GigaChatApiException(int statusCode, string message, string errorCode = null)
            : base(message)
        {
            StatusCode = statusCode;
            ErrorCode = errorCode;
        }
    }
}