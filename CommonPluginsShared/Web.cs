using CommonPlayniteShared;
using CommonPlayniteShared.Common;
using CommonPluginsShared.Extensions;
using CommonPluginsShared.Images;
using CommonPluginsShared.Utilities;
using Playnite.SDK;
using Playnite.SDK.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace CommonPluginsShared
{
    // TODO https://stackoverflow.com/questions/62802238/very-slow-httpclient-sendasync-call

    public enum WebUserAgentType
    {
        Request
    }


    public class HttpHeader
    {
        public string Key { get; set; }
        public string Value { get; set; }
    }


    public class Web
    {
        private static readonly ILogger Logger = LogManager.GetLogger();

        public static string UserAgent => $"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        private static readonly Lazy<HttpClient> SharedClientLazy = new Lazy<HttpClient>(() =>
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            var client = new HttpClient(handler, disposeHandler: true)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };

            client.DefaultRequestHeaders.Add("User-Agent", UserAgent);
            return client;
        }, true);

        private static HttpClient SharedClient => SharedClientLazy.IsValueCreated ? SharedClientLazy.Value : null;

        /// <summary>
        /// Creates an <see cref="HttpClientHandler"/> with gzip/deflate decompression enabled.
        /// Used by per-call clients so compressed store/API responses decode correctly.
        /// </summary>
        private static HttpClientHandler CreateHttpClientHandler()
        {
            return new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
        }

        /// <summary>
        /// Returns the shared lazy <see cref="HttpClient"/> (created on first use if not initialized explicitly).
        /// </summary>
        private static HttpClient GetHttpClientForStringDownload()
        {
            return SharedClientLazy.Value;
        }

        // Initialization tracking
        private static readonly object InitLock = new object();
        private static Task _initializationTask = null;
        private static volatile Exception _initializationException = null;

        private const int MaxRedirects = 5;

        static Web()
        {
        }

        public static bool IsInitialized => SharedClientLazy.IsValueCreated;

        /// <summary>
        /// Initialize shared HttpClient. When <paramref name="createInBackground"/> is true this will kick off
        /// background initialization and return a Task that can be awaited to observe completion and exceptions.
        /// </summary>
        public static Task InitializeAsync(bool createInBackground = true)
        {
            lock (InitLock)
            {
                if (SharedClientLazy.IsValueCreated)
                {
                    return Task.CompletedTask;
                }

                if (_initializationTask != null)
                {
                    return _initializationTask;
                }

                if (createInBackground)
                {
                    _initializationTask = Task.Run(() =>
                    {
                        // Accessing Value will run the factory and may throw; let the task capture the exception
                        var _ = SharedClientLazy.Value;
                    });

                    // capture exception for quick synchronous checks if needed
                    _initializationTask.ContinueWith(t =>
                    {
                        if (t.IsFaulted)
                        {
                            _initializationException = t.Exception?.GetBaseException();
                        }
                    }, TaskContinuationOptions.ExecuteSynchronously);

                    return _initializationTask;
                }
                else
                {
                    try
                    {
                        var _ = SharedClientLazy.Value;
                        return Task.CompletedTask;
                    }
                    catch (Exception)
                    {
                        // propagate synchronous exception to caller
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// Synchronous convenience method for callers that require blocking initialization.
        /// This will wait for initialization to complete and will propagate exceptions.
        /// </summary>
        public static void InitializeAndWait(bool createInBackground = true)
        {
            var t = InitializeAsync(createInBackground);
            t.GetAwaiter().GetResult();

            if (_initializationException != null)
            {
                throw _initializationException;
            }
        }

        // Backwards-compatible Initialize wrapper that preserves previous signature.
        public static void Initialize(bool createInBackground = true)
        {
            // Fire-and-forget like before but store the task so callers can observe it via InitializeAsync if needed
            try
            {
                _ = InitializeAsync(createInBackground);
            }
            catch (Exception ex)
            {
                // Preserve old behavior of logging while still allowing callers to use InitializeAsync/InitializeAndWait
                Common.LogError(ex, false, "Failed to create shared HttpClient");
            }
        }


        private static string StrWebUserAgentType(WebUserAgentType userAgentType)
        {
            switch (userAgentType)
            {
                case WebUserAgentType.Request:
                    return "request";
                default:
                    break;
            }

            return string.Empty;
        }


        /// <summary>
        /// Download file image and resize in icon format (64x64).
        /// </summary>
        /// <param name="imageFileName"></param>
        /// <param name="url"></param>
        /// <param name="imagesCachePath"></param>
        /// <param name="pluginName"></param>
        /// <returns></returns>
        public static Task<bool> DownloadFileImage(string imageFileName, string url, string imagesCachePath, string pluginName)
        {
            string PathImageFileName = Path.Combine(imagesCachePath, pluginName.ToLower(), imageFileName);

            if (!System.StringExtensions.IsHttpUrl(url))
            {
                return Task.FromResult(false);
            }

            using (var client = new HttpClient())
            {
                try
                {
                    var cachedFile = HttpFileCache.GetWebFile(url);


                    if (string.IsNullOrEmpty(cachedFile))
                    {
                        //logger.Warn("Web file not found: " + url);
                        return Task.FromResult(false);
                    }

                    ImageTools.Resize(cachedFile, 64, 64, PathImageFileName);
                }
                catch (Exception ex)
                {
                    if (!url.Contains("steamcdn-a.akamaihd.net", StringComparison.InvariantCultureIgnoreCase) && !ex.Message.Contains("(403)"))
                    {
                        Common.LogError(ex, false, $"Error on download {url}");
                    }
                    return Task.FromResult(false);
                }
            }

            // Delete file is empty
            try
            {
                if (File.Exists(PathImageFileName + ".png"))
                {
                    FileInfo fi = new FileInfo(PathImageFileName + ".png");
                    if (fi.Length == 0)
                    {
                        File.Delete(PathImageFileName + ".png");
                    }
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, $"Error on delete file image");
                return Task.FromResult(false);
            }

            return Task.FromResult(true);
        }

        public static async Task<bool> DownloadFileImageTest(string url)
        {
            if (!url.ToLower().Contains("http"))
            {
                return false;
            }

            using (var client = new HttpClient())
            {
                try
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                    HttpResponseMessage response = await client.GetAsync(url).ConfigureAwait(false);

                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on download {url}");
                    return false;
                }
            }

            return true;
        }


        /// <summary>
        /// Download file stream.
        /// </summary>
        /// <param name="url"></param>
        /// <returns></returns>
        public static async Task<Stream> DownloadFileStream(string url)
        {
            using (var client = new HttpClient())
            {
                try
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                    HttpResponseMessage response = await client.GetAsync(url).ConfigureAwait(false);
                    return await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on download {url}");
                    return null;
                }
            }
        }

        public static async Task<Stream> DownloadFileStream(string url, List<HttpCookie> cookies)
        {
            HttpClientHandler handler = new HttpClientHandler();
            if (cookies != null)
            {
                handler.CookieContainer = CreateCookiesContainer(cookies);
            }

            using (var client = new HttpClient(handler))
            {
                try
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                    HttpResponseMessage response = await client.GetAsync(url).ConfigureAwait(false);
                    return await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on download {url}");
                    return null;
                }
            }
        }


        /// <summary>
        /// Download string data and keep url parameter when there is a redirection.
        /// </summary>
        /// <param name="url"></param>
        /// <returns></returns>
        public static async Task<string> DownloadStringDataKeepParam(string url)
        {
            using (var client = new HttpClient())
            {
                var request = new HttpRequestMessage()
                {
                    RequestUri = new Uri(url),
                    Method = HttpMethod.Get
                };

                HttpResponseMessage response;
                try
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                    response = await client.SendAsync(request).ConfigureAwait(false);

                    var uri = response.RequestMessage.RequestUri.ToString();
                    if (uri != url)
                    {
                        var urlParams = url.Split('?').ToList();
                        if (urlParams.Count == 2)
                        {
                            uri += "?" + urlParams[1];
                        }

                        return await DownloadStringDataKeepParam(uri).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on download {url}");
                    return string.Empty;
                }

                if (response == null)
                {
                    return string.Empty;
                }

                int statusCode = (int)response.StatusCode;

                // We want to handle redirects ourselves so that we can determine the final redirect Location (via header)
                if (statusCode >= 300 && statusCode <= 399)
                {
                    var redirectUri = response.Headers.Location;
                    if (!redirectUri.IsAbsoluteUri)
                    {
                        redirectUri = new Uri(request.RequestUri.GetLeftPart(UriPartial.Authority) + redirectUri);
                    }

                    Common.LogDebug(string.Format("DownloadStringData() redirecting to {0}", redirectUri));

                    return await DownloadStringDataKeepParam(redirectUri.ToString()).ConfigureAwait(false);
                }
                else
                {
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
        }


        /// <summary>
        /// Download compressed string data.
        /// </summary>
        /// <param name="url"></param>
        /// <returns></returns>
        public static async Task<string> DownloadStringDataWithGz(string url)
        {
            HttpClientHandler handler = new HttpClientHandler()
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            using (HttpClient client = new HttpClient(handler))
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                return await client.GetStringAsync(url).ConfigureAwait(false);
            }
        }

		public static async Task<string> DownloadStringData(string url)
        {
            return await DownloadStringData(url, 0).ConfigureAwait(false);
		}

		/// <summary>
		/// Download string data with manage redirect url.
		/// </summary>
		/// <param name="url"></param>
		/// <returns></returns>
		public static async Task<string> DownloadStringData(string url, int redirectDepth = 0)
        {
            if (redirectDepth >= MaxRedirects)
            {
                Logger.Warn($"Maximum redirect depth {MaxRedirects} reached for {url}");
                return string.Empty;
            }

            using (var request = new HttpRequestMessage()
            {
                RequestUri = new Uri(url),
                Method = HttpMethod.Get
            })
            {
                try
                {
                    using (var response = await GetHttpClientForStringDownload().SendAsync(request).ConfigureAwait(false))
                    {
                        return await ProcessDownloadStringResponse(response, request, redirectDepth).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on download {url}");
                    return string.Empty;
                }
            }
        }

        private static async Task<string> ProcessDownloadStringResponse(HttpResponseMessage response, HttpRequestMessage request, int redirectDepth)
        {
            if (response == null)
            {
                return string.Empty;
            }

            int statusCode = (int)response.StatusCode;

            // Handle redirects similarly to previous logic
            if (statusCode >= 300 && statusCode <= 399)
            {
                var redirectUri = response.Headers.Location;
                if (redirectUri == null)
                {
                    Logger.Warn($"DownloadStringData() redirect response missing Location header for {request?.RequestUri}");
                    return string.Empty;
                }

                if (!redirectUri.IsAbsoluteUri)
                {
                    redirectUri = new Uri(request.RequestUri.GetLeftPart(UriPartial.Authority) + redirectUri);
                }

                Common.LogDebug(string.Format("DownloadStringData() redirecting to {0}", redirectUri));

                // perform recursive call afterwards with increased depth
                return await DownloadStringData(redirectUri.ToString(), redirectDepth + 1).ConfigureAwait(false);
            }
            else
            {
                // Keep returning the body for non-2xx (callers may still parse); log so 4xx/5xx are visible.
                WarnIfNonSuccessStatusCode(statusCode, request?.RequestUri?.ToString());
                return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Logs a Warn when <paramref name="statusCode"/> is outside the 2xx range; does not alter the download result.
        /// </summary>
        private static void WarnIfNonSuccessStatusCode(int statusCode, string url)
        {
            if (statusCode < 200 || statusCode >= 400)
            {
                Logger.Warn($"DownloadStringData() with statuscode {statusCode} for {url}");
            }
        }

        /// <summary>
        /// Download string data with a specific UserAgent.
        /// </summary>
        /// <param name="url"></param>
        /// <param name="userAgentType"></param>
        /// <returns></returns>
        public static async Task<string> DownloadStringData(string url, WebUserAgentType userAgentType)
        {
            using (var client = new HttpClient())
            {
                var request = new HttpRequestMessage()
                {
                    RequestUri = new Uri(url),
                    Method = HttpMethod.Get
                };

                HttpResponseMessage response;
                try
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                    client.DefaultRequestHeaders.UserAgent.TryParseAdd(StrWebUserAgentType(userAgentType));
                    response = await client.SendAsync(request).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on download {url}");
                    return string.Empty;
                }

                if (response == null)
                {
                    return string.Empty;
                }

                int statusCode = (int)response.StatusCode;
                if (statusCode == 200)
                {
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
                else
                {
                    Logger.Warn($"DownloadStringData() with statuscode {statusCode} for {url}");
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// Download string data with custom cookies.
        /// </summary>
        /// <param name="url"></param>
        /// <param name="cookies"></param>
        /// <param name="userAgent"></param>
        /// <returns></returns>
        public static async Task<string> DownloadStringData(string url, List<HttpCookie> cookies = null, string userAgent = "", bool keepParam = false, int redirectDepth = 0)
        {
            if (redirectDepth >= MaxRedirects)
            {
                Logger.Warn($"Maximum redirect depth {MaxRedirects} reached for {url}");
                return string.Empty;
            }
            HttpClientHandler handler = CreateHttpClientHandler();
            if (cookies != null)
            {
                handler.CookieContainer = CreateCookiesContainer(cookies);
            }

            var request = new HttpRequestMessage()
            {
                RequestUri = new Uri(url),
                Method = HttpMethod.Get
            };

            HttpResponseMessage response;
            using (var client = new HttpClient(handler, disposeHandler: true))
            {
                if (userAgent.IsNullOrEmpty())
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                }
                else
                {
                    client.DefaultRequestHeaders.Add("User-Agent", userAgent);
                }

                try
                {
                    response = await client.SendAsync(request).ConfigureAwait(false);
                    int statusCode = (int)response.StatusCode;
                    bool IsRedirected = (request.RequestUri.ToString() != url) || (statusCode >= 300 && statusCode <= 399);

                    // We want to handle redirects ourselves so that we can determine the final redirect Location (via header)
                    if (IsRedirected)
                    {
                        string urlNew = request.RequestUri.ToString();
                        var redirectUri = response.Headers.Location;
                        if (!redirectUri?.IsAbsoluteUri ?? false)
                        {
                            redirectUri = new Uri(request.RequestUri.GetLeftPart(UriPartial.Authority) + redirectUri);
                            urlNew = redirectUri.ToString();
                        }

                        if (keepParam)
                        {
                            var urlParams = url.Split('?').ToList();
                            if (urlParams.Count == 2)
                            {
                                var urlNewParams = urlNew.Split('?').ToList();
                                if (urlNewParams.Count == 2)
                                {
                                    if (urlParams[1] != urlNewParams[1])
                                    {
                                        urlNew += "&" + urlParams[1];
                                    }
                                }
                                else
                                {
                                    urlNew += "?" + urlParams[1];
                                }
                            }
                        }

                        Common.LogDebug(string.Format("DownloadStringData() redirecting to {0}", urlNew));
                        return await DownloadStringData(urlNew, cookies, userAgent, keepParam, redirectDepth + 1).ConfigureAwait(false);
                    }
                    else
                    {
                        // Same contract as ProcessDownloadStringResponse: log non-2xx, still return body.
                        WarnIfNonSuccessStatusCode(statusCode, url);
                        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }

                }
                catch (Exception ex)
                {
                    if (ex.Message.Contains("Section=ResponseHeader Detail=CR"))
                    {
                        Logger.Warn($"Used UserAgent: Anything");
                        return DownloadStringData(url, cookies, "Anything").GetAwaiter().GetResult();
                    }
                    else
                    {
                        Common.LogError(ex, false, $"Error on Get {url}");
                    }
                }
            }

            return string.Empty;
        }

        public static async Task<string> DownloadStringData(string url, CookieContainer cookies = null, string userAgent = "")
        {
            var response = string.Empty;

            HttpClientHandler handler = new HttpClientHandler();
            if (cookies?.Count > 0)
            {
                handler.CookieContainer = cookies;
            }

            using (var client = new HttpClient(handler))
            {
                if (userAgent.IsNullOrEmpty())
                {
                    client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                }
                else
                {
                    client.DefaultRequestHeaders.Add("User-Agent", userAgent);
                }

                HttpResponseMessage result;
                try
                {
                    result = await client.GetAsync(url).ConfigureAwait(false);
                    if (result.IsSuccessStatusCode)
                    {
                        response = await result.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        Logger.Error($"Web error with status code {result.StatusCode.ToString()}");
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on Get {url}");
                }
            }

            return response;
        }

        public static async Task<string> DownloadStringData(string url, List<HttpHeader> httpHeaders = null, List<HttpCookie> cookies = null)
        {
            HttpClientHandler handler = new HttpClientHandler();
            if (cookies != null)
            {
                handler.CookieContainer = CreateCookiesContainer(cookies);
            }

            var request = new HttpRequestMessage()
            {
                RequestUri = new Uri(url),
                Method = HttpMethod.Get
            };

            string response = string.Empty;
            using (var client = new HttpClient(handler))
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);

                if (httpHeaders != null)
                {
                    httpHeaders.ForEach(x =>
                    {
                        client.DefaultRequestHeaders.Add(x.Key, x.Value);
                    });
                }

                HttpResponseMessage result;
                try
                {
                    result = await client.GetAsync(url).ConfigureAwait(false);
                    if (result.IsSuccessStatusCode)
                    {
                        response = await result.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        Logger.Error($"Web error with status code {result.StatusCode.ToString()}");
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on Get {url}");
                }
            }

            return response;
        }

        /// <summary>
        /// Downloads string data from a URL using an optional token and language header.
        /// Optionally performs a pre-request to another URL before the main call.
        /// </summary>
        /// <param name="url">The URL to fetch the data from.</param>
        /// <param name="token">The Bearer token for Authorization header.</param>
        /// <param name="urlBefore">An optional URL to call before the main request (e.g., for session setup).</param>
        /// <param name="langHeader">Optional Accept-Language header value (e.g., "en-US").</param>
        /// <returns>The response content as a string.</returns>
        public static async Task<string> DownloadStringData(string url, string token, string urlBefore = "", string langHeader = "")
        {
            using (var client = new HttpClient())
            {
                // Set the user agent for the request
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);

                // Add Accept-Language header if provided
                if (!langHeader.IsNullOrWhiteSpace())
                {
                    client.DefaultRequestHeaders.Add("Accept-Language", langHeader);
                }

                // Make an optional preliminary request if specified
                if (!urlBefore.IsNullOrWhiteSpace())
                {
                    try
                    {
                        await client.GetStringAsync(urlBefore).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn(ex, $"Pre-request to {urlBefore} failed.");
                    }
                }

                // Add the Authorization header
                if (!token.IsNullOrWhiteSpace())
                {
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
                }

                // Perform the main request
                string result = await client.GetStringAsync(url).ConfigureAwait(false);
                return result;
            }
        }



        /// <summary>
        /// Downloads the rendered page text using an offscreen WebView.
        /// Leaves <see cref="WebViewSettings.UserAgent"/> unset when <paramref name="userAgent"/> is null or whitespace
        /// so Playnite uses the default browser User-Agent and skips the async DevTools override race on dispose.
        /// </summary>
        /// <param name="url">Target URL to navigate to.</param>
        /// <param name="cookies">Optional cookies to inject before navigation.</param>
        /// <param name="userAgent">Optional explicit User-Agent override.</param>
        /// <returns>Rendered page text.</returns>
        public static async Task<string> DownloadPageText(string url, List<HttpCookie> cookies = null, string userAgent = "")
        {
            WebViewSettings webViewSettings = new WebViewSettings
            {
                JavaScriptEnabled = true
            };

            if (!string.IsNullOrWhiteSpace(userAgent))
            {
                webViewSettings.UserAgent = userAgent;
            }

            using (IWebView webView = API.Instance.WebViews.CreateOffscreenView(webViewSettings))
            {
                cookies?.ForEach(x =>
                {
                    string domain = x.Domain.StartsWith(".") ? x.Domain.Substring(1) : x.Domain;
                    webView.SetCookies("https://" + domain, x);
                });

                webView.NavigateAndWait(url);
                return await webView.GetPageTextAsync().ConfigureAwait(false);
            }
        }


        public static async Task<string> DownloadStringDataWithUrlBefore(string url, string urlBefore = "", string langHeader = "")
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);

                if (!langHeader.IsNullOrEmpty())
                {
                    client.DefaultRequestHeaders.Add("Accept-Language", langHeader);
                }

                if (!urlBefore.IsNullOrEmpty())
                {
                    await client.GetStringAsync(urlBefore).ConfigureAwait(false);
                }

                string result = await client.GetStringAsync(url).ConfigureAwait(false);
                return result;
            }
        }


        public static async Task<string> DownloadStringDataJson(string url)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                client.DefaultRequestHeaders.Add("Accept", "*/*");

                string result = await client.GetStringAsync(url).ConfigureAwait(false);
                return result;
            }
        }


        public static async Task<string> PostStringData(string url, string token, StringContent content)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                client.DefaultRequestHeaders.Add("Authorization", "Bearer " + token);
                var response = await client.PostAsync(url, content).ConfigureAwait(false);
                var str = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return str;
            }
        }

        public static async Task<string> PostStringData(string url, StringContent content)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                var response = await client.PostAsync(url, content).ConfigureAwait(false);
                var str = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return str;
            }
        }

        /// <summary>
        /// Post data with a payload.
        /// </summary>
        /// <param name="url"></param>
        /// <param name="payload"></param>
        /// <returns></returns>
        public static async Task<string> PostStringDataPayload(string url, string payload, List<HttpCookie> cookies = null, List<KeyValuePair<string, string>> moreHeader = null)
        {
            //var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
            //var settings = (SettingsSection)config.GetSection("system.net/settings");
            //var defaultValue = settings.HttpWebRequest.UseUnsafeHeaderParsing;
            //settings.HttpWebRequest.UseUnsafeHeaderParsing = true;
            //config.Save(ConfigurationSaveMode.Modified);
            //ConfigurationManager.RefreshSection("system.net/settings");

            var response = string.Empty;

            HttpClientHandler handler = new HttpClientHandler();
            if (cookies != null)
            {
                handler.CookieContainer = CreateCookiesContainer(cookies);
            }

            using (var client = new HttpClient(handler))
            {
                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                client.DefaultRequestHeaders.Add("accept", "application/json, text/javascript, */*; q=0.01");

                moreHeader?.ForEach(x =>
                {
                    client.DefaultRequestHeaders.Add(x.Key, x.Value);
                });

                HttpContent c = new StringContent(payload, Encoding.UTF8, "application/json");

                HttpResponseMessage result;
                try
                {
                    result = await client.PostAsync(url, c).ConfigureAwait(false);
                    if (result.IsSuccessStatusCode)
                    {
                        response = await result.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        Logger.Error($"Web error with status code {result.StatusCode}");
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on Post {url}");
                }
            }

            //settings.HttpWebRequest.UseUnsafeHeaderParsing = defaultValue;
            //config.Save(ConfigurationSaveMode.Modified);
            //ConfigurationManager.RefreshSection("system.net/settings");

            return response;
        }

        public static async Task<string> PostStringDataCookies(string url, FormUrlEncodedContent formContent, List<HttpCookie> cookies = null)
        {
            var response = string.Empty;

            HttpClientHandler handler = new HttpClientHandler();
            if (cookies != null)
            {
                handler.CookieContainer = CreateCookiesContainer(cookies);
            }

            using (var client = new HttpClient(handler))
            {
                var els = url.Split('/');
                string baseUrl = els[0] + "//" + els[2];

                client.DefaultRequestHeaders.Add("User-Agent", Web.UserAgent);
                client.DefaultRequestHeaders.Add("origin", baseUrl);
                client.DefaultRequestHeaders.Add("referer", baseUrl);

                HttpResponseMessage result;
                try
                {
                    result = await client.PostAsync(url, formContent).ConfigureAwait(false);
                    if (result.IsSuccessStatusCode)
                    {
                        response = await result.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        Logger.Error($"Web error with status code {result.StatusCode.ToString()}");
                    }
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"Error on Post {url}");
                }
            }

            return response;
        }


        private static async Task<Tuple<string, List<HttpCookie>>> DownloadWebView(bool getSource, string url, List<HttpCookie> cookies = null, bool getCookies = false, List<string> domains = null, bool deleteDomainsCookies = false, bool javaScriptEnabled = true, string elementToWaitFor = null, CancellationToken cancellationToken = default)
        {
            WebViewSettings webViewSettings = new WebViewSettings
            {
                UserAgent = UserAgent,
                JavaScriptEnabled = javaScriptEnabled
            };

            using (IWebView webViewOffscreen = API.Instance.WebViews.CreateOffscreenView(webViewSettings))
            {
                try
                {
                    // 1. Set cookies
                    cookies?.ForEach(cookie => webViewOffscreen.SetCookies(url, cookie));

                    // 2. Prepare asynchronous wait
                    using (var loadingCompleted = new ManualResetEventSlim(false))
                    {
                        // Polling for element support
                        CancellationTokenSource cts = new CancellationTokenSource();

                        try
                        {
                            // 3. Navigate and wait for page to be fully loaded
                            webViewOffscreen.Navigate(url);

                            // Hide bot flags
                            // Retry mechanism for V8Context
                            for (int i = 0; i < 10; i++)
                            {
                                if (cancellationToken.IsCancellationRequested) return new Tuple<string, List<HttpCookie>>(string.Empty, null);

                                try
                                {
                                    await webViewOffscreen.EvaluateScriptAsync("Object.defineProperty(navigator, 'webdriver', {get: () => undefined})").ConfigureAwait(false);
                                    break;
                                }
                                catch (Exception ex)
                                {
                                    if (ex.Message.Contains("V8Context"))
                                    {
                                        Common.LogDebug($"DownloadWebView: V8Context not ready for 'webdriver' override, retrying... ({i + 1}/10)");
                                        await Task.Delay(500, cts.Token).ConfigureAwait(false);
                                    }
                                    else
                                    {
                                        throw;
                                    }
                                }
                            }

                            TimeSpan waitTimeout = TimeSpan.FromSeconds(60);

                            // Always start polling to handle Cloudflare challenges even if elementToWaitFor is null
                            _ = Task.Run(async () =>
                            {
                                 try
                                 {
                                     // Initial delay to allow navigation to start
                                     await Task.Delay(500, cts.Token).ConfigureAwait(false);

                                     int consecutiveErrors = 0;

                                     while (!cts.Token.IsCancellationRequested)
                                     {
                                         if (cancellationToken.IsCancellationRequested)
                                         {
                                             loadingCompleted.Set();
                                             break;
                                         }

                                         try
                                         {
                                             // Check if loadingCompleted is already set to avoid unnecessary calls
                                             if (loadingCompleted.IsSet) break;

                                             // Improved script that checks for Cloudflare AND the target element
                                             string safeSelector = Serialization.ToJson(elementToWaitFor);
                                             string script = "(function() { " +
                                                "function isCf() { " +
                                                    "var text = (document.body ? document.body.innerText : '') + (document.documentElement ? document.documentElement.innerText : ''); " +
                                                    "var title = document.title || ''; " +
                                                    "var href = (location && location.href) ? location.href : ''; " +
                                                    "var html = document.documentElement ? (document.documentElement.innerHTML || '') : ''; " +
                                                    "var hasCfTitle = title.includes('Just a moment...') || title.includes('Cloudflare') || title.includes('Client Challenge'); " +
                                                    "var hasFsChallenge = href.indexOf('/_fs-ch-') >= 0 || html.indexOf('/_fs-ch-') >= 0 || html.indexOf('Client Challenge') >= 0; " +
                                                    "var hasCfText = text.includes('Verifying you are human') || " +
                                                    "text.includes('needs to review the security of your connection') || " +
                                                    "text.includes('Performance & security by Cloudflare') || " +
                                                    "text.includes('Ray ID:') || " +
                                                    "text.includes('JavaScript is disabled in your browser'); " +
                                                    "var hasCfSelectors = !!document.querySelector('#cf-challenge-running, .cf-browser-verification, #challenge-form, #loading-error'); " +
                                                    "return hasCfTitle || hasFsChallenge || (hasCfText && hasCfSelectors) || (hasCfText && title.length < 10); " +
                                                "} " +
                                                "if (isCf()) return { ready: false, cf: true }; " +
                                                "var isComplete = document.readyState === 'complete' || document.readyState === 'interactive'; " +
                                                "var text = (document.body ? document.body.innerText : '') + (document.documentElement ? document.documentElement.innerText : ''); " +
                                                "text = text.trim(); " +
                                                (string.IsNullOrEmpty(elementToWaitFor)
                                                    ? "return { ready: isComplete && text.length > 0, cf: false }; "
                                                    : $"return {{ ready: isComplete && !!document.querySelector({safeSelector}), cf: false }}; ") +
                                                "})()";

                                             var jsResult = await webViewOffscreen.EvaluateScriptAsync(script).ConfigureAwait(false);

                                             bool isFound = false;
                                             bool isCf = false;

                                             if (jsResult?.Success == true && jsResult.Result != null)
                                             {
                                                 try
                                                 {
                                                     // jsResult.Result can be a Dictionary<string, object> or ExpandoObject
                                                     if (jsResult.Result is System.Collections.Generic.IDictionary<string, object> dict)
                                                     {
                                                         isFound = dict.ContainsKey("ready") && (bool)dict["ready"];
                                                         isCf = dict.ContainsKey("cf") && (bool)dict["cf"];
                                                     }
                                                     else
                                                     {
                                                         string json = Serialization.ToJson(jsResult.Result);
                                                         var resultObj = Serialization.FromJson<dynamic>(json);
                                                         isFound = (bool)resultObj["ready"];
                                                         isCf = (bool)resultObj["cf"];
                                                     }
                                                 }
                                                 catch (Exception exParsed)
                                                {
                                                    // Fallback for simple results
                                                    string resStr = jsResult.Result.ToString();
                                                    Logger.Warn(exParsed, $"DownloadWebView: Structured parsing failed. Falling back to string check. Result: {resStr.Substring(0, Math.Min(resStr.Length, 150))}...");
                                                    isFound = resStr.Contains("\"ready\":true") || resStr.Contains("ready=True");
                                                    isCf = resStr.Contains("\"cf\":true") || resStr.Contains("cf=True");
                                                }
                                             }

                                             if (isFound && !isCf)
                                             {
                                                 if (!string.IsNullOrEmpty(elementToWaitFor)) Common.LogDebug($"DownloadWebView: Found element '{elementToWaitFor}', stopping wait.");
                                                 else Common.LogDebug($"DownloadWebView: Page ready (no CF detected), stopping wait.");

                                                 loadingCompleted.Set();
                                                 break;
                                             }

                                             if (isCf)
                                             {
                                                 Common.LogDebug($"DownloadWebView: Cloudflare challenge detected for {url}, waiting...");
                                             }
                                             else if (!isFound)
                                             {
                                                 // Diagnostic logging when target not found and not obviously CF
                                                 try
                                                 {
                                                     var diagResult = await webViewOffscreen.EvaluateScriptAsync("(function() { return { title: document.title, len: document.body ? document.body.innerText.length : 0, state: document.readyState }; })()").ConfigureAwait(false);
                                                     if (diagResult?.Success == true && diagResult.Result != null)
                                                     {
                                                         Common.LogDebug($"DownloadWebView Polling: {Serialization.ToJson(diagResult.Result)} (URL: {url})");
                                                     }
                                                 }
                                                 catch { }
                                             }

                                             // Script executed successfully, reset error counter
                                             consecutiveErrors = 0;
                                         }
                                         catch (Exception ex)
                                         {
                                             // Scripts can only be executed within a V8Context.
                                             // This can happen if polling starts before the browser is fully initialized.
                                             if (ex.Message.Contains("V8Context"))
                                             {
                                                 Common.LogDebug($"DownloadWebView: V8Context not ready for selector '{elementToWaitFor}', retrying...");
                                             }
                                             else
                                             {
                                                 consecutiveErrors++;
                                                 string msg = $"Polling error for selector '{elementToWaitFor}': {ex.Message}";

                                                 // Escalate to Warn if persistent
                                                 if (consecutiveErrors >= 5) Logger.Warn(msg);
                                                 else Common.LogDebug(msg);
                                             }
                                         }

                                         await Task.Delay(500, cts.Token).ConfigureAwait(false);
                                     }
                                 }
                                 catch (OperationCanceledException)
                                 {
                                     // Expected when cancelled
                                 }
                            }, cts.Token);

                            if (Application.Current?.Dispatcher?.CheckAccess() == true)
                            {
                                // We are on the UI thread, we must not block it with Wait()
                                var frame = new DispatcherFrame();
                                bool timedOut = false;

                                var timer = new DispatcherTimer { Interval = waitTimeout };
                                timer.Tick += (t, args) =>
                                {
                                    Logger.Error($"Timeout {waitTimeout.TotalSeconds} seconds for {url} (UI Thread).");
                                    timedOut = true;
                                    timer.Stop();
                                    frame.Continue = false;
                                };

                                // Timer to check if loadingCompleted was set by the polling task or loading handler
                                var checkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                                checkTimer.Tick += (t, args) =>
                                {
                                    if (loadingCompleted.IsSet || cancellationToken.IsCancellationRequested)
                                    {
                                        timer.Stop();
                                        checkTimer.Stop();
                                        frame.Continue = false;
                                    }
                                };

                                timer.Start();
                                checkTimer.Start();

                                Dispatcher.PushFrame(frame);

                                timer.Stop();
                                checkTimer.Stop();

                                if (timedOut || cancellationToken.IsCancellationRequested)
                                {
                                    return new Tuple<string, List<HttpCookie>>(string.Empty, null);
                                }
                            }
                            else
                            {
                                // Background thread, use Wait()
                                if (!loadingCompleted.Wait(waitTimeout))
                                {
                                    Logger.Error($"Timeout {waitTimeout.TotalSeconds} seconds for {url}.");
                                    return new Tuple<string, List<HttpCookie>>(string.Empty, null);
                                }
                            }
                        }
                        finally
                        {
                            cts.Cancel();
                            cts.Dispose();
                        }
                    }

                    // 4. Get content
                    if (cancellationToken.IsCancellationRequested) return new Tuple<string, List<HttpCookie>>(string.Empty, null);

                    string data = getSource ? await webViewOffscreen.GetPageSourceAsync().ConfigureAwait(false) : await webViewOffscreen.GetPageTextAsync().ConfigureAwait(false);

                    // 5. Get cookies
                    List<HttpCookie> refreshedCookies = null;
                    if (getCookies)
                    {
                        refreshedCookies = webViewOffscreen.GetCookies();
                        if (domains?.Count > 0)
                        {
                            refreshedCookies = refreshedCookies
                                .Where(c => domains.Any(d => c.Domain.IsEqual(d)))
                                .ToList();
                        }
                    }

                    return new Tuple<string, List<HttpCookie>>(data, refreshedCookies);
                }
                finally
                {
                    // 6. Delete cookies for domains
                    if (deleteDomainsCookies && domains?.Count > 0)
                    {
                        foreach (var domain in domains)
                        {
                            webViewOffscreen.DeleteDomainCookies(domain);
                        }
                    }
                }
            }
        }

        /// <param name="deleteDomainsCookies">When true, purges <paramref name="domains"/> from the shared CEF jar after the request. Default false (zero impact on library plugins).</param>
        public static async Task<Tuple<string, List<HttpCookie>>> DownloadJsonDataWebView(string url, List<HttpCookie> cookies = null, bool getCookies = false, List<string> domains = null, bool deleteDomainsCookies = false, bool javaScriptEnabled = true, string elementToWaitFor = null, CancellationToken cancellationToken = default)
        {
            return await DownloadWebView(false, url, cookies, getCookies, domains, deleteDomainsCookies, javaScriptEnabled, elementToWaitFor, cancellationToken).ConfigureAwait(false);
        }

        /// <param name="deleteDomainsCookies">When true, purges <paramref name="domains"/> from the shared CEF jar after the request. Default false (zero impact on library plugins).</param>
        public static async Task<Tuple<string, List<HttpCookie>>> DownloadSourceDataWebView(string url, List<HttpCookie> cookies = null, bool getCookies = false, List<string> domains = null, bool deleteDomainsCookies = false, bool javaScriptEnabled = true, string elementToWaitFor = null, CancellationToken cancellationToken = default)
        {
            return await DownloadWebView(true, url, cookies, getCookies, domains, deleteDomainsCookies, javaScriptEnabled, elementToWaitFor, cancellationToken).ConfigureAwait(false);
        }


        private static CookieContainer CreateCookiesContainer(List<HttpCookie> cookies)
        {
            CookieContainer cookieContainer = new CookieContainer
            {
                PerDomainCapacity = 100,
                Capacity = 300,
                MaxCookieSize = 4096 * 10
            };

            int addedCount = 0;
            int skippedCount = 0;
            int errorCount = 0;

            var cookiesByDomain = cookies.GroupBy(c => c.Domain ?? "null");
            Common.LogDebug($"Cookies distribution: {string.Join(", ", cookiesByDomain.Select(g => $"{g.Key}={g.Count()}"))}");

            foreach (HttpCookie cookie in cookies)
            {
                if (string.IsNullOrEmpty(cookie.Domain))
                {
                    Logger.Warn($"Cookie '{cookie.Name}' has no domain, skipping");
                    skippedCount++;
                    continue;
                }

                try
                {
                    string fixedValue = UtilityTools.FixCookieValue(cookie.Value);
                    string domainHost = cookie.Domain.Trim().TrimStart('.');
                    if (domainHost.IsNullOrEmpty())
                    {
                        skippedCount++;
                        continue;
                    }

                    // URI-based Add is more reliable than Cookie.Domain alone (Steam community SSO).
                    Uri cookieUri = new Uri("https://" + domainHost + "/");
                    Cookie c = new Cookie(cookie.Name, fixedValue)
                    {
                        Path = cookie.Path.IsNullOrEmpty() ? "/" : cookie.Path,
                        Secure = cookie.Secure,
                        HttpOnly = cookie.HttpOnly
                    };

                    if (cookie.Expires.HasValue)
                    {
                        c.Expires = cookie.Expires.Value;
                    }

                    cookieContainer.Add(cookieUri, c);
                    addedCount++;
                }
                catch (CookieException ex)
                {
                    errorCount++;
                    Logger.Error($"CookieException for '{cookie.Name}' on domain '{cookie.Domain}': {ex.Message}");
                }
                catch (Exception ex)
                {
                    errorCount++;
                    Common.LogError(ex, true, $"Failed to add cookie: {cookie.Name} - Domain: {cookie.Domain}");
                }
            }

            Common.LogDebug($"CookieContainer: {addedCount} added, {skippedCount} skipped, {errorCount} errors from {cookies.Count} total");
            Common.LogDebug($"Final container count: {cookieContainer.Count}");

            return cookieContainer;
        }

        private static async Task<Tuple<string, int, string>> PostJsonWithClient(HttpClient client, string url, string payload, List<HttpHeader> headers)
        {
            try
            {
                using (var content = new StringContent(payload ?? string.Empty, Encoding.UTF8, "application/json"))
                using (var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content })
                {
                    if (headers != null)
                    {
                        foreach (var header in headers)
                        {
                            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                        }
                    }

                    using (var response = await client.SendAsync(request).ConfigureAwait(false))
                    {
                        var body = response != null ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : string.Empty;
                        var retry = response?.Headers?.RetryAfter?.ToString();
                        return Tuple.Create(body, response != null ? (int)response.StatusCode : 0, retry);
                    }
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, $"Error on PostJson {url}");
                return Tuple.Create(string.Empty, 0, (string)null);
            }
        }

        /// <summary>
        /// Post a JSON payload using the shared HttpClient when available and return body, status code and Retry-After header.
        /// </summary>
        public static async Task<Tuple<string, int, string>> PostJsonWithSharedClientWithStatus(string url, string payload, List<HttpHeader> headers = null)
        {
            if (SharedClient == null)
            {
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Add("User-Agent", UserAgent);
                    return await PostJsonWithClient(client, url, payload, headers).ConfigureAwait(false);
                }
            }

            return await PostJsonWithClient(SharedClient, url, payload, headers).ConfigureAwait(false);
        }
    }
}
