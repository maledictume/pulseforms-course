namespace PulseForms.Worker;

public static class JobRetryPolicy
{
    public const int MaximumAttempts = 5;
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
}
