using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Fomoxa.Relay.Data
{
    internal sealed class PlayerDataSite : IDisposable
    {
        private readonly HttpClient client;
        private readonly TimeSpan answerPatience;
        private readonly string root;

        public PlayerDataSite(string address, string appId, string secretKey, HttpMessageHandler? handler, TimeSpan answerPatience)
        {
            root = $"{Checked(address)}/api/v1/apps/{Uri.EscapeDataString(CheckedApp(appId))}/";
            string key = CheckedKey(secretKey);
            this.answerPatience = answerPatience;
            handler ??= new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
            client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }

        public async Task<Answer> Call(Func<HttpRequestMessage> ask, CancellationToken cancellation)
        {
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            patience.CancelAfter(answerPatience);
            try
            {
                using HttpRequestMessage request = ask();
                using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, patience.Token);
                byte[] body = response.Content == null ? Array.Empty<byte>() : await response.Content.ReadAsByteArrayAsync();
                if (response.IsSuccessStatusCode)
                {
                    return new Answer(body, response.Headers.ETag?.Tag);
                }

                throw Refusal(response.StatusCode, body);
            }
            catch (HttpRequestException lost)
            {
                throw new PlayerDataException(PlayerDataErrorCode.Unreachable, "the Fomoxa Relay API cannot be reached", cause: lost);
            }
            catch (OperationCanceledException late) when (!cancellation.IsCancellationRequested)
            {
                throw new PlayerDataException(PlayerDataErrorCode.Unreachable, "the Fomoxa Relay API did not answer in time", cause: late);
            }
        }

        public Func<HttpRequestMessage> Get(string path) => () => new HttpRequestMessage(HttpMethod.Get, root + path);

        public Func<HttpRequestMessage> Delete(string path) => () => new HttpRequestMessage(HttpMethod.Delete, root + path);

        public Func<HttpRequestMessage> Post(string path, string json) => () => new HttpRequestMessage(HttpMethod.Post, root + path)
        {
            Content = new StringContent(json, new UTF8Encoding(false), "application/json"),
        };

        public void Dispose() => client.Dispose();

        private static string Checked(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? site) || !(site.Scheme == Uri.UriSchemeHttps || (site.Scheme == Uri.UriSchemeHttp && site.IsLoopback)))
            {
                throw new ArgumentException("the address is that of the Fomoxa dashboard and starts with https://", nameof(address));
            }

            return site.GetLeftPart(UriPartial.Authority);
        }

        private static string CheckedApp(string appId) =>
            string.IsNullOrEmpty(appId) ? throw new ArgumentException("pass the AppId of the game", nameof(appId)) : appId;

        private static string CheckedKey(string secretKey)
        {
            if (string.IsNullOrEmpty(secretKey) || !secretKey.StartsWith("sk_", StringComparison.Ordinal))
            {
                throw new ArgumentException("pass a secret key of the app; it starts with sk_ and is made on the Setup tab of the dashboard", nameof(secretKey));
            }

            return secretKey;
        }

        private static PlayerDataException Refusal(HttpStatusCode status, byte[] body)
        {
            string code = "";
            string message = $"the Fomoxa Relay API answered {(int)status}";
            TimeSpan? retryAfter = null;
            var changed = new List<int>();
            try
            {
                if (Json.Read(Encoding.UTF8.GetString(body)) is Dictionary<string, object?> told)
                {
                    code = told.TryGetValue("code", out object? named) ? named as string ?? "" : "";
                    message = told.TryGetValue("message", out object? said) && said is string sentence ? sentence : message;
                    retryAfter = told.TryGetValue("retryAfterSeconds", out object? wait) && wait is long seconds ? TimeSpan.FromSeconds(seconds) : (TimeSpan?)null;
                    if (told.TryGetValue("changed", out object? clashes) && clashes is List<object?> all)
                    {
                        foreach (object? clash in all)
                        {
                            if (clash is Dictionary<string, object?> one && one.TryGetValue("index", out object? place) && place is long index)
                            {
                                changed.Add((int)index);
                            }
                        }
                    }
                }
            }
            catch (FormatException)
            {
                code = "";
            }

            return new PlayerDataException(Meaning(code, status), message, retryAfter, changed, isNoItem: code == "playerDataNotFound");
        }

        private static PlayerDataErrorCode Meaning(string code, HttpStatusCode status) => code switch
        {
            "playerDataChanged" => PlayerDataErrorCode.Changed,
            "playerDataFull" => PlayerDataErrorCode.PlayerFull,
            "sharedDataFull" => PlayerDataErrorCode.SharedFull,
            "storageFull" => PlayerDataErrorCode.StorageFull,
            "accountUnpaid" => PlayerDataErrorCode.AccountUnpaid,
            "playerNotFound" => PlayerDataErrorCode.PlayerNotFound,
            "playerDataInvalid" => PlayerDataErrorCode.InvalidRequest,
            "invalidRequest" => PlayerDataErrorCode.InvalidRequest,
            "secretKeyInvalid" => PlayerDataErrorCode.KeyRefused,
            "appNotFound" => PlayerDataErrorCode.KeyRefused,
            "playerDataNotOffered" => PlayerDataErrorCode.NotOffered,
            "tooManyCalls" => PlayerDataErrorCode.RateLimited,
            _ when status == (HttpStatusCode)429 => PlayerDataErrorCode.RateLimited,
            _ when (int)status >= 500 => PlayerDataErrorCode.Unavailable,
            _ => PlayerDataErrorCode.Unknown,
        };
    }

    internal readonly struct Answer
    {
        public Answer(byte[] body, string? tag)
        {
            Body = body;
            Tag = tag;
        }

        public byte[] Body { get; }

        public string? Tag { get; }

        public Dictionary<string, object?> Fields()
        {
            try
            {
                return Json.Read(Encoding.UTF8.GetString(Body)) as Dictionary<string, object?> ?? throw new FormatException("the JSON is not an object");
            }
            catch (FormatException broken)
            {
                throw Unreadable(broken);
            }
        }

        public static PlayerDataException Unreadable(Exception? cause = null) =>
            new PlayerDataException(PlayerDataErrorCode.Unknown, "the Fomoxa Relay API gave an answer that this version of the package cannot read", cause: cause);
    }
}
