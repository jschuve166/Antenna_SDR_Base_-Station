using System;
using System.Drawing;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class BaseStation : Form
{
    readonly string[] addresses = { "192.168.1.105", "169.254.203.244", "10.12.194.1" };
    readonly ComboBox network = new ComboBox();
    readonly Button connect = new Button();
    readonly Button[] leds = { new Button(), new Button(), new Button() };
    readonly Label status, metrics, lcd;
    readonly Timer timer = new Timer { Interval = 1000 };
    readonly HttpClient client = new HttpClient(new HttpClientHandler {
        UseProxy = false, AllowAutoRedirect = false
    }) { Timeout = TimeSpan.FromSeconds(3) };
    string server;
    bool busy, closing;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new BaseStation());
    }

    Label Line(string text, int top)
    {
        var label = new Label { Text = text };
        label.SetBounds(24, top, 450, 44);
        Controls.Add(label);
        return label;
    }

    BaseStation()
    {
        Text = "Base Station";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Segoe UI", 11);
        BackColor = Color.White;
        ForeColor = Color.FromArgb(25, 52, 76);
        ClientSize = new Size(500, 338);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Line("Pi Base Station", 18).Font = new Font(Font.FontFamily, 18, FontStyle.Bold);

        network.DropDownStyle = ComboBoxStyle.DropDownList;
        network.Items.AddRange(new[] { "Wi-Fi", "Ethernet", "USB" });
        network.SelectedIndex = 0;
        network.SetBounds(24, 72, 282, 32);
        connect.SetBounds(322, 68, 152, 36);
        connect.Click += async (s, e) => {
            if (server == null) {
                server = "http://" + addresses[network.SelectedIndex] + ":5000";
                network.Enabled = false;
                status.Text = "Connecting...";
                await Send("/heartbeat");
            } else {
                await Send("/disconnect");
            }
        };
        Controls.AddRange(new Control[] { network, connect });
        status = Line("", 117);
        metrics = Line("", 160);
        lcd = Line("", 272);
        string[] colors = { "red", "yellow", "green" };
        for (int i = 0; i < leds.Length; i++) {
            string color = colors[i];
            leds[i].Name = color;
            leds[i].SetBounds(24 + 154 * i, 205, 142, 46);
            leds[i].Click += async (s, e) => await Send("/toggle/" + color);
            Controls.Add(leds[i]);
        }
        ResetPanel("Disconnected");
        timer.Tick += async (s, e) => await Send("/heartbeat");
    }

    void ResetPanel(string message)
    {
        timer.Stop();
        server = null;
        network.Enabled = true;
        connect.Text = "Connect";
        status.Text = message;
        metrics.Text = lcd.Text = "";
        foreach (var led in leds) {
            led.Text = led.Name.ToUpperInvariant();
            led.BackColor = SystemColors.Control;
            led.Enabled = false;
        }
    }

    // Only one request at a time. Never retry an uncertain LED toggle.
    async Task Send(string path)
    {
        if (busy || server == null) return;
        busy = true;
        timer.Stop();
        connect.Enabled = false;
        try {
            using (var request = new HttpRequestMessage(HttpMethod.Post, server + path)) {
                request.Headers.Add("Origin", server);
                using (var response = await client.SendAsync(request)) {
                    response.EnsureSuccessStatusCode();
                    if (path == "/disconnect") {
                        ResetPanel("Disconnected");
                        return;
                    }
                    string json = await response.Content.ReadAsStringAsync();
                    var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                    var states = (Dictionary<string, object>)data["leds"];
                    status.Text = "Connected   /   " + server;
                    metrics.Text = String.Format("CPU   {0}%         {1:F1} °C         RAM   {2}%",
                                                 data["cpu"], data["temperature"], data["ram"]);
                    lcd.Text = "LCD   " + data["lcd"];
                    foreach (var led in leds) {
                        bool on = (bool)states[led.Name];
                        led.Text = led.Name.ToUpperInvariant() + (on ? "   ON" : "   OFF");
                        led.BackColor = on ? Color.FromName(led.Name) : SystemColors.Control;
                        led.ForeColor = on && led.Name == "green" ? Color.White : Color.Black;
                        led.Enabled = true;
                    }
                    connect.Text = "Disconnect";
                    timer.Start();
                }
            }
        } catch (Exception) {
            ResetPanel("Connection lost. Check the Pi and selected network.");
        } finally {
            busy = false;
            connect.Enabled = true;
        }
    }

    // The Pi also expires the session if the PC or network disappears.
    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        if (server != null && e.CloseReason != CloseReason.WindowsShutDown) {
            e.Cancel = true;
            if (closing) return;
            closing = true;
            Hide();
            while (busy) await Task.Delay(50);
            await Send("/disconnect");
            Close();
            return;
        }
        base.OnFormClosing(e);
    }
}
