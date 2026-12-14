// © Mayanktaker Computers & Web Development | https://mayanktaker.com
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using TraceLog;
using XDM.Core.HttpServer;

namespace XDM.Tests
{
    // Regression tests for the loopback HTTP/WebSocket limits and the trace-log cap:
    // the request body is materialised in one array, a frame length is trusted before
    // the payload is read, and the log file grew without limit on capture traffic.
    [TestClass]
    public class HttpRequestLimitsTests
    {
        [TestMethod]
        public void ParseContextRejectsOversizedDeclaredBody()
        {
            var raw = "POST /blob-upload HTTP/1.1\r\n" +
                      "Host: 127.0.0.1\r\n" +
                      "Content-Length: 999999999\r\n" +
                      "Connection: close\r\n\r\n";

            Assert.ThrowsException<IOException>(() => ParseOneRequest(raw));
        }

        [TestMethod]
        public void ParseContextRejectsMalformedContentLength()
        {
            var raw = "POST /sync HTTP/1.1\r\n" +
                      "Host: 127.0.0.1\r\n" +
                      "Content-Length: not-a-number\r\n" +
                      "Connection: close\r\n\r\n";

            Assert.ThrowsException<IOException>(() => ParseOneRequest(raw));
        }

        [TestMethod]
        public void ParseContextAcceptsNormalSizedBody()
        {
            var body = "{\"path\":\"/sync\"}";
            var raw = "POST /sync HTTP/1.1\r\n" +
                      "Host: 127.0.0.1\r\n" +
                      $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\n" +
                      "Connection: close\r\n\r\n" +
                      body;

            var ctx = ParseOneRequest(raw);
            Assert.AreEqual("/sync", ctx.RequestPath);
            Assert.AreEqual(body, Encoding.UTF8.GetString(ctx.RequestBody!));
        }

        [TestMethod]
        public void ReadMessageRejectsOversizedFrame()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            using var client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            using var server = listener.AcceptTcpClient();

            var headers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Sec-WebSocket-Key"] = new List<string> { "dGhlIHNhbXBsZSBub25jZQ==" }
            };
            using var session = WebSocketSession.Accept(server, headers);
            Assert.IsNotNull(session, "handshake failed");

            // FIN + text, 64-bit length, 20 MiB declared: refused before any payload read
            var frame = new byte[10];
            frame[0] = 0x81;
            frame[1] = 0x7F;
            var declared = 20L * 1024 * 1024;
            for (int i = 0; i < 8; i++)
            {
                frame[2 + i] = (byte)((declared >> (8 * (7 - i))) & 0xFF);
            }
            client.GetStream().Write(frame, 0, frame.Length);
            client.GetStream().Flush();

            Assert.IsNull(session!.ReadMessage(), "an oversized frame must end the session");
        }

        [TestMethod]
        public void LogRotatesWhenFileExceedsCap()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ff-logtest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "log.txt");
            try
            {
                // Pre-size the trace at the 5 MB cap so the next line has to rotate it
                using (var fs = new FileStream(path, FileMode.Create))
                {
                    fs.SetLength(5 * 1024 * 1024);
                }

                Log.InitFileBasedTrace(path);
                var rotated = path + ".1";
                Assert.IsTrue(File.Exists(rotated), "previous trace was not rotated");
                Assert.IsTrue(new FileInfo(path).Length < 4096,
                    "the trace should continue in a fresh file");
            }
            finally
            {
                // The logger is global: leave it writing to the console only
                Log.InitFileBasedTrace(string.Empty);
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // Sends one raw request through a loopback socket pair and parses it server-side
        private static RequestContext ParseOneRequest(string raw)
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            using var client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            using var server = listener.AcceptTcpClient();

            var bytes = Encoding.UTF8.GetBytes(raw);
            var stream = client.GetStream();
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();

            server.ReceiveTimeout = 2000;
            return HttpParser.ParseContext(server);
        }
    }
}
