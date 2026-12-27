/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using MimeKit;
using magic.node;
using magic.node.contracts;
using magic.node.extensions;
using magic.signals.contracts;
using magic.lambda.http.contracts;
using magic.lambda.http.services.helpers;

namespace magic.lambda.http.services
{
    /// <summary>
    /// Class encapsulating the invocation of a single HTTP request from a declaration
    /// specified as a Node object.
    /// </summary>
    public class MagicHttp : IMagicHttp
    {
        const string ContentTypeHeader = "Content-Type";
        const string ApplicationJson = "application/json";

        // Default HTTP headers for an empty HTTP request.
        static readonly Dictionary<string, string> DEFAULT_HEADERS_EMPTY_REQUEST =
            new Dictionary<string, string> {
                { "Accept", ApplicationJson },
            };

        // Default HTTP headers for an HTTP request with a payload.
        static readonly Dictionary<string, string> DEFAULT_HEADERS_REQUEST =
            new Dictionary<string, string> {
                { ContentTypeHeader, ApplicationJson },
                { "Accept", ApplicationJson },
            };

        // Characters ending the base of an URL, which is its scheme and host.
        static readonly char[] _endOfBase = ['/', '?', '#'];

        // Maximum number of redirect hops followed for one invocation.
        const int MaxRedirects = 10;

        // HTTP headers decorating the content object rather than the request message.
        static readonly string[] CONTENT_HEADERS =
        {
            "Allow",
            "Content-Disposition",
            "Content-Encoding",
            "Content-Language",
            "Content-Length",
            "Content-Location",
            "Content-MD5",
            "Content-Range",
            ContentTypeHeader,
            "Expires",
            "Last-Modified",
        };

        // Lambda to request object converters, to semantically transform from a lambda object to an object value of some sort.
        readonly static Dictionary<string, Func<ISignaler, Dictionary<string, string>, Node, string, Task<object>>> _requestTransformers =
            new Dictionary<string, Func<ISignaler, Dictionary<string, string>, Node, string, Task<object>>>
            {
                {
                    ApplicationJson, Sync(RequestTransformers.TransformToJson)
                },
                {
                    "application/x-json", Sync(RequestTransformers.TransformToJson)
                },
                {
                    "application/hyperlambda", Sync(RequestTransformers.TransformToHyperlambda)
                },
                {
                    "application/x-hyperlambda", Sync(RequestTransformers.TransformToHyperlambda)
                },
                {
                    "application/www-form-urlencoded", Sync(RequestTransformers.TransformToUrlEncoded)
                },
                {
                    "application/x-www-form-urlencoded", Sync(RequestTransformers.TransformToUrlEncoded)
                },
                {
                    "multipart/form-data", RequestTransformers.MultipartFormDataAsync
                },
            };
        
        // Response object to lambda converters, to semantically transform from a response object to a lambda object.
        readonly static Dictionary<string, Func<ISignaler, HttpContent, Task<Node>>> _responseTransformers =
            new Dictionary<string, Func<ISignaler, HttpContent, Task<Node>>>
        {
            {
                ApplicationJson, ResponseTransformers.TransformFromJson
            },
            {
                "application/x-json", ResponseTransformers.TransformFromJson
            },
            {
                "application/hyperlambda", ResponseTransformers.TransformFromHyperlambda
            },
            {
                "application/x-hyperlambda", ResponseTransformers.TransformFromHyperlambda
            },
            {
                "application/www-form-urlencoded", ResponseTransformers.TransformFromUrlEncoded
            },
            {
                "application/x-www-form-urlencoded", ResponseTransformers.TransformFromUrlEncoded
            },
        };

        readonly HttpClient _client;

        /// <summary>
        /// Creates an instance of your type.
        /// </summary>
        /// <param name="client">Actual HttpClient implementation</param>
        public MagicHttp(HttpClient client)
        {
            _client = client;
        }

        /// <inheritdoc />
        public async Task Invoke(
            ISignaler signaler,
            HttpMethod method,
            Node input)
        {
            var cancellationToken = signaler.GetCancellationToken();

            // Sanitcy checking invocation.
            VerifyArguments(input);

            /*
             * [timeout] applies per request and is enforced through cancellation instead of
             * mutating the shared client's Timeout, which races across concurrent invocations
             * and leaks into invocations not declaring the argument.
             */
            var timeoutCts = ApplyTimeout(input, ref cancellationToken);

            // Checking if user wants to use SSE.
            var useSse = input.Children.Any(x => x.Name == ".sse");

            // Bodyless verbs accept neither a payload nor a filename.
            var bodyless = method.Method.ToLowerInvariant() is "get" or "delete";
            if (bodyless && input.Children.Any(x => x.Name == "payload" || x.Name == "filename"))
                throw new HyperlambdaException($"Do not supply a [payload] or [filename] argument to [{input.Name}]");

            /*
             * Redirects are followed manually rather than by the handler (see AddMagicHttp), such
             * that every hop can be re-verified against the whitelist before it is issued -
             * otherwise a pinned host could redirect the caller to a host the pin never granted.
             */
            var request = CreateRequestMessage(method, input, out var headers);
            try
            {
                var hops = 0;
                while (true)
                {
                    /*
                     * Every hop is verified, the first one too, since its [url-params] placeholders
                     * are substituted by CreateRequestMessage above, AFTER the signaler verified the
                     * pin against the raw template - and a placeholder value can add path segments
                     * of its own.
                     */
                    VerifyUrl(signaler, input.Name, request);

                    // Payload type of request, implying 'PUT', 'POST' or 'PATCH'.
                    if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Delete)
                    {
                        var content = await GetRequestContentAsync(signaler, input, headers);
                        AddContentHeaders(content, headers);
                        request.Content = content;
                    }

                    using (var response = await _client.SendAsync(
                        request,
                        useSse ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead,
                        cancellationToken))
                    {
                        // Following redirects manually, re-verifying each hop against the whitelist.
                        var next = FollowRedirect(signaler, input, method, request, headers, response, ref hops);
                        if (next != null)
                        {
                            request = next;
                            continue;
                        }

                        await GetResponse(signaler, response, input);
                        return;
                    }
                }
            }
            finally
            {
                timeoutCts?.Dispose();
                request.Dispose();
            }
        }

        /*
         * Sanity checks the arguments supplied to the invocation.
         */
        static void VerifyArguments(Node input)
        {
            if (input.Children.Any(x =>
                x.Name != "payload" &&
                x.Name != "query" &&
                x.Name != "url-params" &&
                x.Name != "filename" &&
                x.Name != "headers" &&
                x.Name != "token" &&
                x.Name != "timeout" &&
                x.Name != ".sse" &&
                x.Name != "convert"))
                throw new HyperlambdaException($"Only supply [query], [payload], [filename], [headers], [convert], [timeout], [.sse] and [token] to [{input.Name}]");
        }

        /*
         * Links the token to the [timeout] argument, if given, and returns the source enforcing it, or null.
         */
        static CancellationTokenSource ApplyTimeout(Node input, ref CancellationToken cancellationToken)
        {
            var timeoutNode = input.Children.FirstOrDefault(x => x.Name == "timeout");
            if (timeoutNode == null)
                return null;

            var timeout = timeoutNode.GetEx<int>();
            if (timeout < 1 || timeout > 600)
                throw new HyperlambdaException("[timeout] must be between 1 and 600 seconds");

            timeoutNode.UnTie();
            var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
            cancellationToken = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, timeoutCts.Token).Token;
            return timeoutCts;
        }

        /*
         * Returns the request following the specified redirect response, or null if the response
         * is not a redirect to follow. The caller verifies it against the whitelist before sending it.
         */
        static HttpRequestMessage FollowRedirect(
            ISignaler signaler,
            Node input,
            HttpMethod method,
            HttpRequestMessage request,
            Dictionary<string, string> headers,
            HttpResponseMessage response,
            ref int hops)
        {
            if (!IsRedirect(response.StatusCode))
                return null;

            var location = response.Headers.Location ?? GetRawLocation(response);
            if (location == null)
                return null;

            if (hops++ >= MaxRedirects)
                throw new HyperlambdaException($"More than {MaxRedirects} redirects while invoking [{input.Name}]");

            var previous = request.RequestUri;
            request.Dispose();
            var target = new Uri(previous, location);
            return CreateRedirectRequest(method, previous, headers, target, response.StatusCode);
        }

        /*
         * Exchanges the {placeholders} of the URL with their values.
         *
         * A value in the path or the query is encoded, such that it is always one path segment, or one query value,
         * and never can change which resource the URL leads to. The base of the URL is the author's choice of
         * server, and is used as is.
         */
        static string ApplyUrlParams(string url, IEnumerable<Node> urlParams)
        {
            var scheme = url.IndexOf("://", StringComparison.Ordinal);
            var start = url.IndexOfAny(_endOfBase, scheme == -1 ? 0 : scheme + 3);
            var head = start == -1 ? url : url.Substring(0, start);
            var tail = start == -1 ? "" : url.Substring(start);
            foreach (var idx in urlParams)
            {
                var name = "{" + idx.Name + "}";
                if (!head.Contains(name) && !tail.Contains(name))
                    throw new HyperlambdaException($"Could not find {name} argument in URL");

                var value = idx.GetEx<string>();
                head = head.Replace(name, value);
                if (!tail.Contains(name))
                    continue;

                // These are not changed by encoding them, and would remove a part of the path.
                if (value is "." or "..")
                    throw new HyperlambdaException($"'{value}' is not a legal value for the {name} argument in the URL", true, 400);
                tail = tail.Replace(name, Uri.EscapeDataString(value ?? ""));
            }
            return head + tail;
        }

        /// <summary>
        /// Creates a new HTTP request message and returns to caller.
        /// </summary>
        /// <param name="method">HTTP method to use.</param>
        /// <param name="input">Input declaration node.</param>
        /// <param name="headers">HTTP headers collection.</param>
        /// <returns>HTTP request message</returns>
        public virtual HttpRequestMessage CreateRequestMessage(
            HttpMethod method,
            Node input,
            out Dictionary<string, string> headers)
        {
            // Retrieving arguments to invocation.
            var url = input.GetEx<string>();
            headers = input.Children
                .FirstOrDefault(x => x.Name == "headers")?
                .Children
                .ToDictionary(lhs => lhs.Name, rhs => rhs.GetEx<string>()) ?? new Dictionary<string, string>();

            // Applying default headers that are used if no [headers] argument was supplied.
            if (headers.Count == 0)
                AddDefaultRequestHeaders(headers, method);

            // Applying Bearer token if specified.
            var token = input.Children
                .FirstOrDefault(x => x.Name == "token")?
                .GetEx<string>();

            // Checking if caller supplied a [token] argument.
            if (token != null)
                headers["Authorization"] = $"Bearer {token}";

            // Retrieving URL parameters.
            var urlParams = input.Children.FirstOrDefault(x => x.Name == "url-params");
            if (urlParams != null)
            {
                url = ApplyUrlParams(url, urlParams.Children);
            }

            // Retrieving query parameters.
            var queryNode = input.Children.FirstOrDefault(x => x.Name == "query");
            var queryValues = queryNode?.Value != null ?
                queryNode.Evaluate().ToDictionary(lhs => lhs.Name, rhs => rhs.GetEx<string>()) :
                queryNode?
                    .Children
                    .ToDictionary(lhs => lhs.Name, rhs => rhs.GetEx<string>()) ?? new Dictionary<string, string>();
            var query = string.Join('&', queryValues.Select(x => x.Key + "=" + WebUtility.UrlEncode(x.Value)));
            if (query != string.Empty)
                url = url + "?" + query;

            // Creating our request message.
            var result = new HttpRequestMessage(method, new Uri(url));

            // Associating each non-content HTTP header with the request message.
            AddRequestHeaders(headers, method, result);

            // Returning result to caller.
            return result;
        }

        /// <summary>
        /// Registers a semantic request Content-Type handler allowing you to transform from a lambda object
        /// to some sort of request content object automatically.
        /// </summary>
        /// <param name="contentType">Content-Type to handle</param>
        /// <param name="functor">Function to create a request object for Content-Type</param>
        public static void AddRequestHandler(
            string contentType,
            Func<ISignaler, Dictionary<string, string>, Node, string, object> functor)
        {
            _requestTransformers[contentType] = Sync(functor);
        }

        /// <summary>
        /// Registers a semantic request Content-Type handler allowing you to transform from a lambda object
        /// to some sort of request content object automatically, for handlers that need to await other slots.
        /// </summary>
        /// <param name="contentType">Content-Type to handle</param>
        /// <param name="functor">Function to create a request object for Content-Type</param>
        public static void AddRequestHandler(
            string contentType,
            Func<ISignaler, Dictionary<string, string>, Node, string, Task<object>> functor)
        {
            _requestTransformers[contentType] = functor;
        }

        /// <summary>
        /// Registers a semantic response Content-Type handler allowing you to transform from a content object
        /// to a lambda object automatically.
        /// </summary>
        /// <param name="contentType">Content-Type to handle</param>
        /// <param name="functor">Function to create a lambda object for Content-Type</param>
        public static void AddResponseHandler(
            string contentType,
            Func<ISignaler, HttpContent, Task<Node>> functor)
        {
            _responseTransformers[contentType] = functor;
        }

        #region [ -- Private helper methods -- ]

        /*
         * Adapts a request transformer that has nothing to await.
         */
        static Func<ISignaler, Dictionary<string, string>, Node, string, Task<object>> Sync(
            Func<ISignaler, Dictionary<string, string>, Node, string, object> functor)
        {
            return (signaler, headers, payload, slotName) => Task.FromResult(functor(signaler, headers, payload, slotName));
        }

        /*
         * Adds default HTTP request headers.
         *
         * These are HTTP headers used only if no explicit headers collection was specified by caller.
         */
        static void AddDefaultRequestHeaders(Dictionary<string, string> headers, HttpMethod method)
        {
            switch (method.Method.ToLowerInvariant())
            {
                case "get":
                case "delete":

                    foreach (var idx in DEFAULT_HEADERS_EMPTY_REQUEST)
                    {
                        headers[idx.Key] = idx.Value;
                    }
                    break;

                default:

                    foreach (var idx in DEFAULT_HEADERS_REQUEST)
                    {
                        headers[idx.Key] = idx.Value;
                    }
                    break;
            }
        }

        /*
         * Adds per invocation specified HTTP request CONTENT headers.
         */
        static void AddRequestHeaders(
            Dictionary<string, string> headers,
            HttpMethod method,
            HttpRequestMessage result)
        {
            foreach (var idx in headers.Keys)
            {
                if (CONTENT_HEADERS.Contains(idx))
                {
                    // These HTTP headers we simply ignore, since they're added to the content object later.
                    // However, if such headers are added to GET or DELETE invocation, it's considered a bug.
                    if (string.Equals(method.Method, "get", StringComparison.OrdinalIgnoreCase) || string.Equals(method.Method, "delete", StringComparison.OrdinalIgnoreCase))
                        throw new HyperlambdaException($"You cannot decorate an HTTP GET or DELETE request with content type of headers");
                }
                else
                {
                    // These are the only HTTP headers we're interested in adding to the request message itself.
                    result.Headers.Add(idx, headers[idx]);
                }
            }
        }

        /*
         * Returns true if the response asks the caller to redirect to another URL.
         */
        static bool IsRedirect(HttpStatusCode status) =>
            status == HttpStatusCode.MovedPermanently ||
            status == HttpStatusCode.Redirect ||
            status == HttpStatusCode.SeeOther ||
            status == HttpStatusCode.TemporaryRedirect ||
            status == HttpStatusCode.PermanentRedirect;

        /*
         * Returns the raw Location header value when the typed property refuses to parse it,
         * which happens for some relative locations real servers emit.
         */
        static Uri GetRawLocation(HttpResponseMessage response) =>
            response.Headers.TryGetValues("Location", out var raw) &&
            raw.Any() &&
            Uri.TryCreate(raw.First(), UriKind.RelativeOrAbsolute, out var result) ?
                result : null;

        /*
         * Creates the request for the next redirect hop, preserving the method and payload for
         * 307/308, forcing a plain GET for 303 (See Other) regardless of method, switching
         * other methods than GET and DELETE to GET for 301/302, and never carrying the bearer
         * token nor content headers to a hop where they no longer apply.
         */
        static HttpRequestMessage CreateRedirectRequest(
            HttpMethod method,
            Uri previous,
            Dictionary<string, string> headers,
            Uri target,
            HttpStatusCode status)
        {
            var preserve = status == HttpStatusCode.TemporaryRedirect || status == HttpStatusCode.PermanentRedirect;
            var newMethod = preserve ||
                method == HttpMethod.Get ||
                (method == HttpMethod.Delete && status != HttpStatusCode.SeeOther) ?
                method : HttpMethod.Get;
            var bodyless = newMethod == HttpMethod.Get || newMethod == HttpMethod.Delete;

            // Stripping headers that cannot decorate the next hop.
            var filtered = new Dictionary<string, string>();
            foreach (var idx in headers)
            {
                // The platform does not carry the bearer token to a different host, and neither do we.
                if (idx.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase) &&
                    !target.GetLeftPart(UriPartial.Authority).Equals(previous.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
                    continue;

                // Content headers cannot decorate a request without a body.
                if (bodyless && CONTENT_HEADERS.Contains(idx.Key))
                    continue;

                filtered[idx.Key] = idx.Value;
            }

            var request = new HttpRequestMessage(newMethod, target);
            AddRequestHeaders(filtered, newMethod, request);
            return request;
        }

        /*
         * Verifies an URL against the whitelist in scope, re-checking the pin the same way the
         * signaler did, so both the substituted first URL and every redirect hop stays inside the
         * vocabulary granted to the caller.
         */
        static void VerifyUrl(ISignaler signaler, string slot, HttpRequestMessage request)
        {
            var whitelist = signaler.Peek<List<Node>>("whitelist");
            if (whitelist == null)
                return;

            VerifyUrl(whitelist, slot, request.RequestUri);

            /*
             * A Host header decides which site the request reaches, since the handler takes the TLS
             * server name, the certificate name and the virtual host from it, while it connects to
             * the address of the URL. The site it names must be granted too, otherwise a pinned URL
             * grants every site served from the same address.
             */
            var host = request.Headers.Host;
            if (host != null)
                VerifyUrl(whitelist, slot, new UriBuilder(request.RequestUri) { Host = new Uri("http://" + host).Host }.Uri);
        }

        /*
         * Verifies a single URL against the specified whitelist.
         */
        static void VerifyUrl(List<Node> whitelist, string slot, Uri url)
        {
            if (!whitelist.Any(x =>
                x.Name == slot &&
                (x.Value == null || UrlWhitelistComparer.Matches(x.Get<string>(), url.ToString()))))
                throw new HyperlambdaException($"Slot [{slot}] is not allowed to access '{url}' in current scope");
        }

        /*
         * Creates an HTTP content object for HTTP invocations requiring such things (POST, PUT and PATCH).
         */
        static async Task<HttpContent> GetRequestContentAsync(
            ISignaler signaler,
            Node input,
            Dictionary<string, string> headers)
        {
            // Using [payload] node if available.
            var payloadNode = input.Children.FirstOrDefault(x => x.Name == "payload");

            // Prioritising [payload] argument.
            var content = payloadNode != null ?
                await GetRequestContentContentAsync(signaler, input, payloadNode, headers) :
                await GetRequestFileContentAsync(signaler, input);

            // Making sure we support our 3 primary content types.
            if (content is Stream stream)
                return new StreamContent(stream);

            if (content is byte[] bytes)
                return new ByteArrayContent(bytes);

            return new StringContent(content as string);
        }

        /*
         * Creates an HTTP content object from some sort of inline, and/or stream content object.
         */
        static async Task<object> GetRequestContentContentAsync(
            ISignaler signaler,
            Node input,
            Node payloadNode,
            Dictionary<string, string> headers)
        {
            // Checking if caller supplied a [payload] value or not, alternatives are structured lambda object.
            if (payloadNode.Value == null)
            {
                /*
                 * Figuring out Content-Type of request payload to make sure we correctly transform into the specified value.
                 *
                 * Notice, a structured payload without a Content-Type is transformed to JSON, so the request must also say
                 * it is JSON. Otherwise [headers] without a Content-Type would send a JSON body as "text/plain".
                 */
                if (!headers.TryGetValue(ContentTypeHeader, out var requestContentType))
                {
                    requestContentType = ApplicationJson;
                    headers[ContentTypeHeader] = requestContentType;
                }
                var contentType = ContentType.Parse(requestContentType);

                if (_requestTransformers.TryGetValue(contentType.MimeType, out var functor))
                    return await functor(signaler, headers, payloadNode, input.Name);

                // No transformer for specified Content-Type exists.
                throw new HyperlambdaException($"I don't know how to transform a lambda object to Content-Type of '{contentType}'");
            }
            else
            {
                // [payload] contains a value object of some sort.
                return payloadNode.GetEx<object>();
            }
        }

        /*
         * Creates an HTTP content object wrapping a file.
         */
        static async Task<object> GetRequestFileContentAsync(ISignaler signaler, Node input)
        {
            // If no [content] was given we check if caller supplied a [filename] argument.
            var filename = input.Children.FirstOrDefault(x => x.Name == "filename")?.GetEx<string>();
            if (filename == null)
                throw new HyperlambdaException($"Supply either [payload] or [filename] to [{input.Name}]");

            /*
             * Caller supplied a [filename] argument, hence using it as a stream content object -
             * opened through its slot rather than the file service, and deliberately WITHOUT
             * exempting it from the whitelist, since the path came from the caller. The slot throws
             * if the file doesn't exist, so no separate existence check is needed.
             */
            var file = new Node("", filename);
            await signaler.SignalAsync("io.stream.open-file", file);
            return (Stream)file.Value;
        }

        /*
         * Adds the HTTP content headers to the specified content object (POST, PUT and PATCH).
         */
        static void AddContentHeaders(HttpContent content, Dictionary<string, string> headers)
        {
            // Associating each content HTTP header with the content.
            foreach (var idx in headers.Keys)
            {
                switch (idx)
                {
                    case "Allow":
                    case "Content-Disposition":
                    case "Content-Encoding":
                    case "Content-Language":
                    case "Content-Length":
                    case "Content-Location":
                    case "Content-MD5":
                    case "Content-Range":
                    case ContentTypeHeader:
                    case "Expires":
                    case "Last-Modified":

                        // These are the only HTTP headers relevant to our HTTP content object.
                        if (content.Headers.Contains(idx))
                            content.Headers.Remove(idx);
                        content.Headers.Add(idx, headers[idx]);
                        break;
                }
            }
        }

        /*
         * Extracts the response content from the specified response message, and
         * puts it into the specified node.
         */
        static async Task GetResponse(
            ISignaler signaler,
            HttpResponseMessage response,
            Node result)
        {
            // Checking if caller wants to automatically convert result to lambda.
            var convert = result.Children.FirstOrDefault(x => x.Name == "convert")?.GetEx<bool>() ?? false;

            // Checking if caller wants to use SSE.
            var sse = result.Children.FirstOrDefault(x => x.Name == ".sse")?.Clone() ?? null;

            // House cleaning.
            result.Clear();

            // Status code.
            result.Value = (int)response.StatusCode;

            // Ensuring we clean up after ourselves.
            using (var content = response.Content)
            {
                // HTTP headers, also figuring out the content type, defaulting to 'application/json' unless explicitly overridden by endpoint.
                var contentType = AddHeaders(response, content, result);

                // Checking if we're using SSE.
                if (sse != null)
                    await AddSseEvents(signaler, content, sse, result);
                else
                    await AddContent(signaler, content, result, convert, contentType);
            }
        }

        /*
         * Adds the response's headers to the result, and returns the content type of the response.
         */
        static string AddHeaders(HttpResponseMessage response, HttpContent content, Node result)
        {
            var contentType = ApplicationJson;
            if (!response.Headers.Any() && !content.Headers.Any())
                return contentType;

            var headers = new Node("headers");
            foreach (var idx in response.Headers)
            {
                headers.Add(new Node(idx.Key, string.Join(", ", idx.Value)));
            }
            foreach (var idx in content.Headers)
            {
                if (string.Equals(idx.Key, "content-type", StringComparison.OrdinalIgnoreCase))
                    contentType = ContentType.Parse(idx.Value.First()).MimeType;
                headers.Add(new Node(idx.Key, string.Join(", ", idx.Value)));
            }
            result.Add(headers);
            return contentType;
        }

        /*
         * Evaluates the specified SSE lambda once for every line streamed from the response.
         */
        static async Task AddSseEvents(ISignaler signaler, HttpContent content, Node sse, Node result)
        {
            using (var reader = new StreamReader(await content.ReadAsStreamAsync()))
            {
                string line;
                while ((line = await reader.ReadLineAsync().WaitAsync(signaler.GetCancellationToken())) is not null)
                {
                    signaler.ThrowIfCancelled();
                    var exe = sse.Clone();
                    var args = new Node(".arguments");
                    args.Add(new Node("message", line));
                    exe.Insert(0, args);
                    result.Add(exe);
                    await signaler.SignalAsync("eval", exe, skipWhitelist: true);
                    exe.UnTie();
                }
            }
        }

        /*
         * Adds the response's content to the result, converting it if the caller asked for it and we know how to.
         */
        static async Task AddContent(ISignaler signaler, HttpContent content, Node result, bool convert, string contentType)
        {
            // Checking if caller wants to automatically convert and if we've got response converters registered for Content-Type.
            if (convert && _responseTransformers.TryGetValue(contentType, out var functor))
                result.Add(await functor(signaler, content));
            else if (contentType.StartsWith("text/", StringComparison.Ordinal))
                result.Add(new Node("content", await content.ReadAsStringAsync()));
            else
                result.Add(new Node("content", await content.ReadAsByteArrayAsync()));
        }

        #endregion
    }
}
