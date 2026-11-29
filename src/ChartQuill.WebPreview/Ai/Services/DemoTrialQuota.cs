using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace ChartQuill.WebPreview.Ai.Services;

internal sealed class DemoTrialQuota(string path, int limit)
{
    private sealed record Trial(string Address, DateTimeOffset ExpiresAt, bool NeedsPlan, bool CanSpeak = true,
        string? ReviewId = null, string? ReviewSpeech = null);

    private readonly object gate = new();
    private readonly Dictionary<string, Trial> trials = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> used = File.Exists(path)
        ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(path)) ?? throw new InvalidDataException("试用额度记录无效。")
        : new Dictionary<string, int>(StringComparer.Ordinal);

    public string Begin(IPAddress address, bool needsPlan = false)
    {
        string key = AddressKey(address);
        lock (gate)
        {
            var count = used.GetValueOrDefault(key);
            if (count >= limit) throw new AgentApiException("您的试用次数已达上限。", 429, code: "trial_limit_reached");

            used[key] = count + 1;
            try
            {
                File.WriteAllText(path + ".new", JsonSerializer.Serialize(used));
                File.Move(path + ".new", path, overwrite: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (count == 0) used.Remove(key);
                else used[key] = count;
                throw new AgentApiException("试用额度暂时无法核对。请稍后再试。", 503);
            }

            var now = DateTimeOffset.UtcNow;
            foreach (var expired in trials.Where(entry => entry.Value.ExpiresAt <= now).Select(entry => entry.Key).ToArray())
                trials.Remove(expired);
            var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            trials.Add(token, new Trial(key, now.AddMinutes(10), needsPlan));
            return token;
        }
    }

    public void UseForPlan(IPAddress address, string token)
    {
        lock (gate)
        {
            var trial = GetTrial(address, token);
            if (!trial.NeedsPlan) throw InvalidTrial();
            trials[token] = trial with { NeedsPlan = false };
        }
    }

    public void AttachReview(IPAddress address, string token, string reviewId)
    {
        lock (gate)
        {
            var trial = GetTrial(address, token);
            trials[token] = trial with { ReviewId = reviewId };
        }
    }

    public void RecordReviewOutcome(string reviewId, string message)
    {
        lock (gate)
        {
            var match = trials.FirstOrDefault(entry => entry.Value.ReviewId == reviewId);
            if (match.Key is not null)
                trials[match.Key] = match.Value with { ReviewId = null, ReviewSpeech = message };
        }
    }

    public string UseForSpeech(IPAddress address, string token, string text, bool reviewOutcome)
    {
        lock (gate)
        {
            var trial = GetTrial(address, token);
            if (reviewOutcome)
            {
                if (trial.ReviewSpeech is not { } outcome) throw InvalidTrial();
                trials[token] = trial with { ReviewSpeech = null };
                return outcome;
            }
            if (!trial.CanSpeak) throw InvalidTrial();
            trials[token] = trial with { CanSpeak = false };
            return text;
        }
    }

    private Trial GetTrial(IPAddress address, string token) =>
        token.Length == 32 && trials.TryGetValue(token, out var trial) && trial.ExpiresAt > DateTimeOffset.UtcNow && trial.Address == AddressKey(address)
            ? trial : throw InvalidTrial();

    private static AgentApiException InvalidTrial() => new("本轮语音凭证已使用或过期。请重新发起对话。", 409);

    private static string AddressKey(IPAddress address) => Convert.ToHexStringLower(SHA256.HashData(
        (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).GetAddressBytes()));
}
