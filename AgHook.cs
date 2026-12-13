using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace PhoneBoxAgHook
{
    internal static class Program
    {
        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            object val;
            return dict != null && dict.TryGetValue(key, out val) && val != null ? val.ToString() : "";
        }

        public static int Main(string[] args)
        {
            string mode = "pre";
            int port = 8765;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--mode" && i + 1 < args.Length)
                {
                    mode = args[i + 1].ToLowerInvariant();
                    i++;
                }
                else if (args[i] == "--port" && i + 1 < args.Length)
                {
                    int.TryParse(args[i + 1], out port);
                    i++;
                }
            }

            string stdinRaw = Console.In.ReadToEnd();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string tokenPath = Path.Combine(baseDir, "ag_token.txt");
            if (!File.Exists(tokenPath))
            {
                Console.WriteLine(mode == "stop" ? "{}" : "{\"decision\":\"ask\",\"reason\":\"Token ausente\"}");
                return 0;
            }
            string token = File.ReadAllText(tokenPath, Encoding.ASCII).Trim();
            JavaScriptSerializer js = new JavaScriptSerializer();

            Dictionary<string, object> input = null;
            try
            {
                if (!string.IsNullOrEmpty(stdinRaw))
                {
                    input = js.Deserialize<Dictionary<string, object>>(stdinRaw);
                }
            }
            catch { }

            if (mode == "stop")
            {
                try
                {
                    string reason = GetStr(input, "terminationReason");
                    string lastInput = GetStr(input, "lastUserInput");
                    if (lastInput.Length > 120) lastInput = lastInput.Substring(0, 117) + "...";
                    string title = "Antigravity concluiu";
                    string body = !string.IsNullOrEmpty(lastInput) ? lastInput : ("Status: " + reason);

                    string payload = js.Serialize(new Dictionary<string, object>
                    {
                        { "token", token },
                        { "title", title },
                        { "body", body }
                    });
                    PostJson(string.Format("http://127.0.0.1:{0}/api/ag/notify", port), payload, 1500);
                }
                catch { }
                Console.WriteLine("{}");
                return 0;
            }

            try
            {
                string toolName = "tool";
                string argsText = "";
                string summary = "";
                object tcObj;
                if (input != null && input.TryGetValue("toolCall", out tcObj) && tcObj is Dictionary<string, object>)
                {
                    Dictionary<string, object> tc = (Dictionary<string, object>)tcObj;
                    toolName = GetStr(tc, "name");
                    object argsObj;
                    if (tc.TryGetValue("args", out argsObj) && argsObj is Dictionary<string, object>)
                    {
                        Dictionary<string, object> a = (Dictionary<string, object>)argsObj;
                        string cmd = GetStr(a, "CommandLine");
                        string path = GetStr(a, "Path");
                        string targetFile = GetStr(a, "TargetFile");
                        if (!string.IsNullOrEmpty(cmd)) summary = cmd;
                        else if (!string.IsNullOrEmpty(path)) summary = path;
                        else if (!string.IsNullOrEmpty(targetFile)) summary = targetFile;
                        argsText = js.Serialize(a);
                    }
                }
                if (string.IsNullOrEmpty(summary))
                {
                    summary = GetStr(input, "lastUserInput");
                }
                if (summary.Length > 180) summary = summary.Substring(0, 177) + "...";
                if (argsText.Length > 320) argsText = argsText.Substring(0, 317) + "...";

                string payload = js.Serialize(new Dictionary<string, object>
                {
                    { "token", token },
                    { "tool", toolName },
                    { "summary", summary },
                    { "args", argsText }
                });

                string resp = PostJson(string.Format("http://127.0.0.1:{0}/api/ag/hook", port), payload, 27000);
                Dictionary<string, object> parsedResp = js.Deserialize<Dictionary<string, object>>(resp);
                string decision = GetStr(parsedResp, "decision");
                string reason = GetStr(parsedResp, "reason");
                if (decision != "allow" && decision != "deny" && decision != "ask" && decision != "force_ask")
                {
                    decision = "ask";
                }
                Console.WriteLine(js.Serialize(new Dictionary<string, object>
                {
                    { "decision", decision },
                    { "reason", reason }
                }));
                return 0;
            }
            catch
            {
                Console.WriteLine("{\"decision\":\"ask\",\"reason\":\"PhoneBox indisponivel\"}");
                return 0;
            }
        }

        private static string PostJson(string url, string json, int timeoutMs)
        {
            ServicePointManager.Expect100Continue = false;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.Proxy = null;
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            req.ContentLength = bytes.Length;
            using (Stream s = req.GetRequestStream())
            {
                s.Write(bytes, 0, bytes.Length);
            }
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }
    }
}
