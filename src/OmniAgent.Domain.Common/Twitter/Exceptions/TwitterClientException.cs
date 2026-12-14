using System;

namespace OmniAgent.Twitter.Exceptions;

public class TwitterClientException : Exception
{
    public int? HttpStatusCode { get; set; }

    public string? RequestUrl { get; set; }

    public string? ApiErrorMsg { get; set; }

    public int? RateLimitLimit { get; set; }

    public int? RateLimitRemaining { get; set; }

    public DateTime? RateLimitReset { get; set; }

    public TwitterClientException()
    {
    }

    public TwitterClientException(string message) : base(message)
    {
    }

    public TwitterClientException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}