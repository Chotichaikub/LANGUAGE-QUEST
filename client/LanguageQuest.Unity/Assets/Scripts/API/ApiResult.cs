namespace LanguageQuest.Client.Api
{
    /// <summary>Outcome of an API call. HTTP 0 means no response (network error, timeout, bad URL).</summary>
    public sealed class ApiResult<T> where T : class
    {
        private ApiResult(bool success, long statusCode, T data, string error, string rawBody)
        {
            Success = success;
            StatusCode = statusCode;
            Data = data;
            Error = error;
            RawBody = rawBody;
        }

        public bool Success { get; }
        public long StatusCode { get; }
        public T Data { get; }
        public string Error { get; }
        public string RawBody { get; }

        public static ApiResult<T> Ok(long statusCode, T data, string rawBody) =>
            new ApiResult<T>(true, statusCode, data, null, rawBody);

        public static ApiResult<T> Fail(long statusCode, string error, string rawBody = null) =>
            new ApiResult<T>(false, statusCode, null, error, rawBody);
    }
}
