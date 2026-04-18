using System;
using System.Collections.Generic;
using System.IO;
using System.Linq; // ДОБАВЛЕНО: исправляет ошибку CS1061
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace HttpMonitorApp
{
    public partial class MainWindow : Window
    {
        // Исправлены nullable-предупреждения (CS8618, CS8625)
        private HttpListener? _listener;
        private readonly HttpClient _http = new HttpClient();
        private readonly List<string> _logs = new List<string>();
        private readonly List<string> _posts = new List<string>();
        private readonly Dictionary<string, int> _perMin = new Dictionary<string, int>();
        private bool _run = false;
        private int _cnt = 0, _get = 0, _post = 0;
        private long _dur = 0;
        private DateTime _start;

        public MainWindow() { InitializeComponent(); }

        private async void BtnServer_Click(object sender, RoutedEventArgs e)
        {
            if (_run) { Stop(); return; }
            if (!int.TryParse(txtPort.Text, out int p)) { MessageBox.Show("Введите числовой порт"); return; }
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://localhost:{p}/");
                _listener.Start();
                _run = true; _start = DateTime.Now;
                btnServer.Content = "Остановить";
                AddLog($"Сервер запущен :{p}");
                _ = Task.Run(Listen); // Исправлено CS4014
            }
            catch (Exception ex) { MessageBox.Show($"Ошибка запуска: {ex.Message}"); }
        }

        private void Stop()
        {
            _listener?.Stop();
            _listener?.Close();
            _listener = null;
            _run = false;
            btnServer.Content = "Запустить";
            AddLog("Сервер остановлен");
        }

        private async void Listen()
        {
            while (_run && _listener != null)
            {
                try
                {
                    var ctx = await _listener.GetContextAsync();
                    _ = Task.Run(() => Handle(ctx));
                }
                catch { break; }
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            var sw = System.Diagnostics.Stopwatch.StartNew();

            string method = req.HttpMethod;
            string url = req.Url?.ToString() ?? "unknown"; // Исправлено CS8602
            string body = string.Empty;

            if (method == "POST" && req.HasEntityBody)
            {
                using (var r = new StreamReader(req.InputStream, req.ContentEncoding))
                    body = r.ReadToEnd();
            }

            string resp = string.Empty;
            int code = 200;

            if (method == "GET")
            {
                _get++; _cnt++;
                var up = DateTime.Now - _start;
                resp = $"Server Status: OK\nRequests: {_cnt}\nUptime: {up.TotalMinutes:F1} min";
                res.ContentType = "text/plain";
            }
            else if (method == "POST")
            {
                _post++; _cnt++;
                string id = Guid.NewGuid().ToString().Substring(0, 8);
                string msg = string.IsNullOrEmpty(body) ? "Empty" : (body.Length > 100 ? body.Substring(0, 100) + "..." : body);

                _posts.Add($"[{DateTime.Now:HH:mm:ss}] ID:{id} | {msg}");
                Dispatcher.Invoke(() => txtPosts.Text = string.Join("\n", _posts) + "\n");

                resp = $"{{\"id\":\"{id}\",\"status\":\"saved\"}}";
                res.ContentType = "application/json";
            }
            else
            {
                code = 405;
                resp = "Method Not Allowed";
            }

            byte[] buf = Encoding.UTF8.GetBytes(resp);
            res.ContentLength64 = buf.Length;
            res.StatusCode = code;
            using (var outp = res.OutputStream) outp.Write(buf, 0, buf.Length);

            sw.Stop();
            _dur += sw.ElapsedMilliseconds;

            Dispatcher.Invoke(() =>
            {
                string log = $"[{DateTime.Now:HH:mm:ss}] {method} {url} -> {code} ({sw.ElapsedMilliseconds}ms)";
                _logs.Add(log);
                txtLog.AppendText(log + "\n");
                txtLog.ScrollToEnd();
                txtLogList.Text = string.Join("\n", _logs) + "\n";
                txtLogList.ScrollToEnd();
                UpdateChart();
            });
        }

        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            string url = txtUrl.Text;
            string method = rbGet.IsChecked == true ? "GET" : "POST";
            string body = txtBody.Text;

            btnSend.IsEnabled = false;
            btnSend.Content = "Отправка...";
            txtResponse.Text = "Ожидание...";

            try
            {
                HttpResponseMessage r;
                if (method == "GET")
                {
                    r = await _http.GetAsync(url);
                }
                else
                {
                    var c = new StringContent(body, Encoding.UTF8, "application/json");
                    r = await _http.PostAsync(url, c);
                }
                txtResponse.Text = $"Status: {(int)r.StatusCode}\n\n{await r.Content.ReadAsStringAsync()}";
            }
            catch (Exception ex)
            {
                txtResponse.Text = $"Ошибка: {ex.Message}";
            }
            finally
            {
                btnSend.IsEnabled = true;
                btnSend.Content = "Отправить";
            }
        }

        private void BtnStats_Click(object sender, RoutedEventArgs e)
        {
            double avg = _cnt > 0 ? (double)_dur / _cnt : 0;
            txtStats.Text = $"Всего:{_cnt} | GET:{_get} | POST:{_post} | Ср.время:{avg:F1}мс";
            UpdateChart();
        }

        private void UpdateChart()
        {
            string m = DateTime.Now.ToString("HH:mm");
            if (_perMin.ContainsKey(m)) _perMin[m]++; else _perMin[m] = 1;

            var chart = new StringBuilder();
            chart.AppendLine("=== Нагрузка по минутам (последние 10) ===");
            var last = _perMin.OrderByDescending(x => x.Key).Take(10);
            int max = last.Any() ? last.Max(x => x.Value) : 1;

            foreach (var kv in last)
            {
                int bars = (int)((double)kv.Value / max * 20);
                chart.AppendLine($"{kv.Key}: {new string('#', bars)} ({kv.Value})");
            }
            txtChart.Text = chart.ToString();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (var w = new StreamWriter("logs.txt", false, Encoding.UTF8))
                {
                    w.WriteLine($"=== HTTP Monitor Logs | {DateTime.Now} ===");
                    foreach (var l in _logs) w.WriteLine(l);
                }
                MessageBox.Show("Логи сохранены в logs.txt");
            }
            catch (Exception ex) { MessageBox.Show($"Ошибка сохранения: {ex.Message}"); }
        }

        private void AddLog(string s)
        {
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {s}\n");
            txtLog.ScrollToEnd();
        }
    }
}