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
    readonly Button restart = new Button { Text = "Restart Pi" };
    readonly Button shutdown = new Button { Text = "Shut Down Pi" };
    readonly Button connect = new Button();
    readonly Button tx = new Button();
    readonly Label power, link;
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
        ClientSize = new Size(500, 382);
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
        power = Line("Power", 205);
        link = Line("Link", 205);
        power.SetBounds(24, 205, 142, 46);
        link.SetBounds(178, 205, 142, 46);
        power.TextAlign = link.TextAlign = ContentAlignment.MiddleCenter;
        tx.SetBounds(332, 205, 142, 46);
        tx.Click += async (s, e) => await Send("/toggle/red");
        Controls.Add(tx);
        restart.SetBounds(166, 322, 144, 36);
        shutdown.SetBounds(322, 322, 152, 36);
        restart.Click += PowerAction;
        shutdown.Click += PowerAction;
        Controls.AddRange(new Control[] { restart, shutdown });
        ResetPanel("Disconnected");
        timer.Tick += async (s, e) => await Send("/heartbeat");
    }

    // The Pi accepts only a restricted SSH key for this operation.
    static bool RequestPowerAction(string address, bool powerOff)
    {
        string key = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                     + @"\.ssh\station_restart";
        var start = new System.Diagnostics.ProcessStartInfo {
            FileName = Environment.SystemDirectory + @"\OpenSSH\ssh.exe",
            Arguments = "-F none -o BatchMode=yes -o IdentitiesOnly=yes -o ConnectTimeout=5 "
                      + "-o StrictHostKeyChecking=yes -o HostKeyAlias=station-pi "
                      + "-o UserKnownHostsFile=~/.ssh/station_restart.hosts "
                      + "-i \"" + key + "\" jschuve@" + address + (powerOff ? " shutdown-pi" : " restart-pi"),
            UseShellExecute = false, CreateNoWindow = true
        };
        try {
            using (var ssh = System.Diagnostics.Process.Start(start)) {
                if (ssh.WaitForExit(12000)) return ssh.ExitCode == 0;
                ssh.Kill();
            }
        } catch (System.ComponentModel.Win32Exception) {
            // Missing OpenSSH or the process closed as the timeout expired.
        }
        return false;
    }

    async void PowerAction(object sender, EventArgs args)
    {
        if (server == null) return;
        bool powerOff = sender == shutdown;
        string question = powerOff
            ? "Disconnect and shut down the Raspberry Pi? All Pi sessions will stop.\n\n"
              + "Before unplugging, wait for the LED beside the Pi’s power button to turn solid red."
            : "Disconnect and restart the Raspberry Pi? All Pi sessions will stop.\n\n"
              + "Click Connect again after it boots.";
        var answer = MessageBox.Show(this, question, ((Button)sender).Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes || server == null) return;

        // Finish any heartbeat that started while the confirmation was open.
        string address = addresses[network.SelectedIndex];
        Enabled = false;
        timer.Stop();
        while (busy) await Task.Delay(50);
        if (server != null) {
            await Send("/disconnect");
            string action = powerOff ? "Shutdown" : "Restart";
            ResetPanel("Disconnected. Requesting " + action.ToLowerInvariant() + "...");
            bool accepted = await Task.Run(() => RequestPowerAction(address, powerOff));
            status.Text = "Disconnected. " + action + (accepted ? " requested." : " unconfirmed.");
            if (powerOff)
                metrics.Text = "Unplug only after the LED beside the Pi’s power button turns solid red.";
            else
                metrics.Text = accepted ? "Connect again after boot." : "Check the Pi before retrying.";
        }
        Enabled = true;
    }

    void ResetPanel(string message)
    {
        timer.Stop();
        server = null;
        shutdown.Enabled = restart.Enabled = false;
        network.Enabled = true;
        connect.Text = "Connect";
        status.Text = message;
        metrics.Text = lcd.Text = "";
        power.Text = "Power —";
        link.Text = "Link —";
        tx.Text = "TX —";
        tx.Enabled = false;
        power.BackColor = link.BackColor = tx.BackColor = SystemColors.Control;
        tx.ForeColor = ForeColor;
    }

    // Only one request at a time. Never retry an uncertain LED toggle.
    async Task Send(string path)
    {
        if (busy || server == null) return;
        busy = true;
        timer.Stop();
        connect.Enabled = false;
        tx.Enabled = false;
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
                    bool transmitting = (bool)states["red"];
                    power.Text = (bool)states["green"] ? "Power ON" : "Power OFF";
                    power.BackColor = (bool)states["green"] ? Color.LightGreen : SystemColors.Control;
                    link.Text = (bool)states["yellow"] ? "Link ON" : "Link OFF";
                    link.BackColor = (bool)states["yellow"] ? Color.Gold : SystemColors.Control;
                    tx.Enabled = true;
                    tx.Text = transmitting ? "TX ON" : "TX OFF";
                    tx.BackColor = transmitting ? Color.Firebrick : SystemColors.Control;
                    tx.ForeColor = transmitting ? Color.White : ForeColor;
                    connect.Text = "Disconnect";
                    shutdown.Enabled = restart.Enabled = true;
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
        if (!Enabled && e.CloseReason == CloseReason.UserClosing) {
            e.Cancel = true;
            return;
        }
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
