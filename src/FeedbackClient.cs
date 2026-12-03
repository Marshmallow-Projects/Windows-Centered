using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WindowsCentered
{
    /// <summary>A feedback failure whose message can be shown to the user as-is.</summary>
    internal sealed class FeedbackException : Exception
    {
        public FeedbackException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Sends feature requests to the feedback relay (relay/ in this repository), which files them
    /// as GitHub issues. The app holds no GitHub credentials; the relay does.
    /// </summary>
    internal static class FeedbackClient
    {
        public const int TitleMin = 5;
        public const int TitleMax = 120;
        public const int DescriptionMin = 10;
        public const int DescriptionMax = 5000;

        /// <summary>
        /// The deployed relay, e.g. https://windows-centered-feedback.ACCOUNT.workers.dev/feedback.
        /// While empty, the "Suggest a feature" menu item is hidden.
        /// </summary>
        private const string DefaultEndpoint = "https://windows-centered-feedback.abdulkhokhar29.workers.dev/feedback";

        /// <summary>Lets maintainers point a build at a local relay (`npm run dev` in relay/).</summary>
        private const string EndpointVariable = "WINDOWS_CENTERED_FEEDBACK_URL";

        public static bool IsConfigured
        {
            get { return Endpoint != null; }
        }

        /// <summary>The relay address, or null if none is configured or it isn't HTTPS (or local HTTP).</summary>
        private static Uri Endpoint
        {
            get
            {
                string text = Environment.GetEnvironmentVariable(EndpointVariable);
                if (string.IsNullOrWhiteSpace(text))
                {
                    text = DefaultEndpoint;
                }

                Uri uri;
                if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out uri))
                {
                    return null;
                }

                return uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback) ? uri : null;
            }
        }

        private static string AppVersion
        {
            get
            {
                object[] attributes = typeof(FeedbackClient).Assembly
                    .GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
                return attributes.Length > 0 ? ((AssemblyInformationalVersionAttribute)attributes[0]).InformationalVersion : "unknown";
            }
        }

        /// <summary>Posts a suggestion and returns the new issue's web address (may be empty).</summary>
        /// <exception cref="FeedbackException">With a message suitable for the user.</exception>
        public static async Task<string> SendAsync(string title, string description)
        {
            Uri endpoint = Endpoint;
            if (endpoint == null)
            {
                throw new FeedbackException("Sending suggestions isn't set up in this version of Windows-Centered.");
            }

            // .NET Framework apps default to old TLS versions unless told otherwise. Set here rather
            // than at startup so the networking stack only loads when someone sends feedback.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            Dictionary<string, object> payload = new Dictionary<string, object>
            {
                { "title", title },
                { "description", description },
                { "appVersion", AppVersion },
                { "windowsVersion", Environment.OSVersion.Version.ToString() }
            };

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            using (HttpClient client = new HttpClient())
            using (StringContent content = new StringContent(serializer.Serialize(payload), Encoding.UTF8, "application/json"))
            {
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Windows-Centered/" + AppVersion);

                HttpResponseMessage response;
                string body;
                try
                {
                    response = await client.PostAsync(endpoint, content).ConfigureAwait(false);
                    body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
                catch (HttpRequestException)
                {
                    throw new FeedbackException("Couldn't reach the feedback service. Check your internet connection and try again.");
                }
                catch (TaskCanceledException)
                {
                    throw new FeedbackException("The feedback service didn't answer in time. Please try again later.");
                }

                Dictionary<string, object> reply = ParseReply(serializer, body);
                if (!response.IsSuccessStatusCode)
                {
                    object error;
                    throw new FeedbackException(reply.TryGetValue("error", out error) && error is string
                        ? (string)error
                        : "The feedback service had a problem (" + (int)response.StatusCode + "). Please try again later.");
                }

                object url;
                return reply.TryGetValue("url", out url) && url is string ? (string)url : string.Empty;
            }
        }

        private static Dictionary<string, object> ParseReply(JavaScriptSerializer serializer, string body)
        {
            try
            {
                Dictionary<string, object> reply = serializer.Deserialize<Dictionary<string, object>>(body);
                return reply ?? new Dictionary<string, object>();
            }
            catch (ArgumentException)
            {
                return new Dictionary<string, object>();
            }
            catch (InvalidOperationException)
            {
                return new Dictionary<string, object>();
            }
        }
    }
}
