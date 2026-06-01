using System.Collections.Concurrent;

namespace QuizBee.Web.Services;

public sealed class ClientRateLimiter(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _attempts = new();

    public void Check(string key, int limit, TimeSpan window)
    {
        var queue = _attempts.GetOrAdd(key, _ => new Queue<DateTimeOffset>());
        var now = clock.GetUtcNow();
        lock (queue)
        {
            while (queue.Count > 0 && now - queue.Peek() > window) queue.Dequeue();
            if (queue.Count >= limit) throw new InvalidOperationException("Too many requests. Wait briefly and try again.");
            queue.Enqueue(now);
        }
    }
}
