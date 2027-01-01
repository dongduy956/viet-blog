using System.ClientModel;
using System.Net;
using Google.GenAI;

namespace Assistant.Application.Ai;

public static class AiErrors
{
    private const int TooManyRequests = (int)HttpStatusCode.TooManyRequests;

    public static bool IsQuotaExceeded(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException!)
        {
            var limited = current switch
            {
                ApiException error => (int)error.StatusCode == TooManyRequests,
                ClientResultException error => error.Status == TooManyRequests,
                HttpRequestException error => error.StatusCode == HttpStatusCode.TooManyRequests,
                _ => false
            };
            if (limited) return true;
        }
        return false;
    }
}
