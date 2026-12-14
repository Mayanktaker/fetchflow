// © Mayanktaker Computers & Web Development | https://mayanktaker.com
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using TraceLog;
#if !NET5_0_OR_GREATER
using XDM.Compatibility;
#endif

namespace XDM.Core.HttpServer
{
    internal static class HttpParser
    {
        // Largest loopback request body accepted. Blob chunks are 512 KiB; anything
        // bigger is not this IPC protocol and is refused instead of allocated.
        private const long MaxRequestBodyBytes = 8 * 1024 * 1024;

        public static string ParseRequestStatusLine(string statusLine)
        {
            try
            {
                var arr = statusLine.Split(' ');
                if (arr.Length > 2)
                {
                    return arr[1];
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, ex.Message);
            }
            throw new IOException($"Invalid HTTP status line: {statusLine}");
        }

        internal static void ParseHeader(string headerLine, out string key, out string value)
        {
            var index = headerLine.IndexOf(":");
            if (index > 0)
            {
                key = headerLine.Substring(0, index).Trim();
                value = headerLine.Substring(index + 1).Trim();
                return;
            }
            throw new IOException("Invalid header");
        }

        internal static long ParseContentLength(Dictionary<string, List<string>> headers)
        {
            var value = headers.FirstOrDefault(pair =>
                pair.Key.Equals("Content-Length", StringComparison.InvariantCultureIgnoreCase)).Value?[0];
            if (string.IsNullOrWhiteSpace(value))
            {
                return -1;
            }
            // A malformed or negative length is a broken peer, not a request: report it
            // with the same error type the size limit uses so callers handle one shape
            if (!long.TryParse(value, out var length) || length < 0)
            {
                throw new IOException($"Invalid Content-Length: {value}");
            }
            return length;
        }

        private static bool ShouldKeepAlive(Dictionary<string, List<string>> headers)
        {
            var value = headers.FirstOrDefault(pair =>
                pair.Key.Equals("Connection", StringComparison.InvariantCultureIgnoreCase)).Value?[0] ?? "close";
            if (value.Equals("keep-alive", StringComparison.InvariantCultureIgnoreCase))
            {
                return true;
            }
            return false;
        }

        internal static RequestContext ParseContext(TcpClient tcp)
        {
            string path = "/";
            Dictionary<string, List<string>> headers = new(StringComparer.OrdinalIgnoreCase);
            byte[]? body = null;
            var io = tcp.GetStream();
            var first = true;
            //var lines = LineReader.ReadLines(io);
            foreach (var line in LineReader.ReadLines(io))
            {
                if (first)
                {
                    path = ParseRequestStatusLine(line);
                    first = false;
                    continue;
                }
                ParseHeader(line, out string headerName, out string headerValue);
                var values = headers.GetValueOrDefault(headerName, new List<string>());
                values.Add(headerValue);
                headers[headerName] = values;
            }
            var contentLength = ParseContentLength(headers);
            if (contentLength > MaxRequestBodyBytes)
            {
                // The body is materialised in one array, so an unvalidated length is a
                // direct large-object allocation (and a trivial loopback OOM)
                throw new IOException($"Request body too large: {contentLength}");
            }
            if (contentLength > 0)
            {
                body = new byte[contentLength];
                using var ms = new MemoryStream(body);
                io.CopyTo(ms, contentLength);
                ms.Close();
            }
            return new RequestContext(path, headers, body, tcp, ShouldKeepAlive(headers));
        }

        internal static void CopyTo(this Stream stream, Stream destination, long limit = Int64.MaxValue)
        {
            byte[] buffer = new byte[8192];
            int read;
            while (limit > 0 && (read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, limit))) != 0)
            {
                destination.Write(buffer, 0, read);
                limit -= read;
            }
        }
    }
}
