# Raspberry Pi 5 SDR base station · Phase 1

One Python program controls three LEDs, reads the Pi's CPU temperature, CPU load
and RAM use, and shares them with a browser and an optional 16×2 LCD.
There is no SDR code yet.

## Check the wiring first

Shut down the Pi and disconnect power before wiring. Use BCM numbers in Python.

| Device | BCM | Header pin |
|---|---|---|
| Red LED | 23 | 16 |
| Yellow LED | 24 | 18 |
| Green LED | 25 | 22 |
| SDA | 2 | 3 |
| SCL | 3 | 5 |
| LCD supply (check module rating) | 5 V for typical 5 V module | 2 |
| Common ground | GND | 6 |

* Wire each GPIO through **its own series resistor** (e.g. 470 Ω for a typical
  indicator LED) to the LED anode. Connect the cathode to ground. HIGH lights it.
* **Do not connect 5 V pull-ups to the Pi's 3.3 V GPIO.** If the PCF8574
  backpack pulls SDA/SCL up to 5 V or you are unsure, use a bidirectional I²C
  level shifter. Connect the low side to Pi 3.3 V (pin 1), SDA and SCL, the high
  side to the 5 V supply and backpack SDA and SCL, and share ground.
  Disabling the LCD in software cannot protect the pins from a wired pull-up.
  See [Pi GPIO documentation](https://www.raspberrypi.com/documentation/computers/raspberry-pi.html)
  and [I²C level shifting](https://learn.adafruit.com/adafruit-qt-5v-to-3v-shifter-breakout/pinouts).

## Standalone operation

On the configured Pi, station.service starts the app on boot and lights the green LED.
Double-click **Base Station.exe** on the Windows desktop or run
`base-station` in a fresh PowerShell window. The native app runs without
a browser or WSL. Both Pi power buttons use Windows OpenSSH. The standalone panel.html remains available.
Choose Wi-Fi, Ethernet or USB and click **Connect**. Disconnect closes the panel
session and turns off yellow and red. The Ethernet profile is
temporary, so use Wi-Fi after a reboot. Keep one panel open at a time.

With a verified LCD configured, the Pi shows CPU load, temperature and RAM
while idle. Connect changes it to LED states and GUI CONNECTED. Disconnect
returns to statistics. If the panel loses contact, the Pi
returns to statistics after about five seconds. TX turns off at the same time.

| Indicator | Behavior |
|---|---|
| Green · Power | On while the station service runs. It cannot indicate voltage before software starts. |
| Yellow · Link | On while a control panel sends heartbeats. |
| Red · TX | Click TX to toggle while connected. This is an indicator only. No RF is transmitted. |

### Shut down before unplugging

In **Base Station.exe**, connect and click **Shut Down Pi**. The prompt
defaults to **No**. Choosing **Yes** ends the control session, clears TX and
Link, then requests a clean operating system shutdown over SSH. The app
stays disconnected and cannot confirm when shutdown finishes.

**Wait for the onboard LED beside the Pi 5 power button to turn solid red
before unplugging.** The external LEDs and the connection status cannot
confirm shutdown. If the onboard LED stays green, leave the Pi plugged in
and check its status. See [Raspberry Pi 5 LED states](https://www.raspberrypi.com/documentation/computers/configuration.html).

### Restart the Pi

In **Base Station.exe**, connect and click **Restart Pi**. Choosing **No**
keeps the session active. **Yes** ends the panel session, clears TX and Link,
and sends one operating system reboot request over SSH. The panel stays
disconnected. Once the Pi boots, select Wi-Fi and click **Connect**.
If SSH drops during shutdown, the result may say unconfirmed. Check the Pi
before trying again. A hard power cycle requires external power control.

Restart and shutdown are available only in the native Windows panel. On the configured PC,
Windows OpenSSH uses a dedicated key under `%USERPROFILE%\.ssh\station_restart`
and checks the Pi host key against `station_restart.hosts`. To provision a new
trusted PC, first verify the Pi's SSH host key in WSL and establish key login.
Then run `bash windows/setup-restart.sh` in the repository from WSL. It adds
one restricted key to the Pi's authorized_keys for restart, shutdown and permission
checks. Keep the private key local. To revoke it, remove the matching
station-restart line from the Pi's authorized_keys. Keep existing login keys.


From any Ubuntu (WSL) terminal in VS Code:

```sh
base-station           # Open the Windows control panel
base-station start     # Start the Pi service if stopped
base-station status    # Show service status
base-station stop      # Stop until manual start or next boot
base-station restart   # Restart just the station service
```

The local panel opens without SSH. Service commands use SSH keys and
passwordless sudo for systemctl. Local edits are not uploaded. To install
the launcher from a fresh WSL checkout use
`mkdir -p ~/.local/bin && ln -s "$PWD/base-station" ~/.local/bin/base-station`.
PowerShell launches the GUI only. Use WSL for service commands.

### Rebuilding the Windows app

Close the app and run `.\windows\build.ps1` from a local Windows checkout
in PowerShell. It compiles windows/BaseStation.cs with the installed .NET
Framework compiler, writes %LOCALAPPDATA%\PiStation\bin\base-station.exe
and copies it to the desktop as Base Station.exe. The configured PC already
has that bin directory on the user PATH. On a new PC add it to the user PATH
and reopen PowerShell. Network addresses are at the top of BaseStation.cs.
The app uses the Pi's heartbeat, toggle and disconnect endpoints.

The LCD line reports disabled, an I²C error, or the last screen sent.
Successful writes cannot confirm visible pixels. Direct browser access at
http://192.168.1.105:5000/ is read-only. Use the native app or panel.html to connect and toggle TX.

## Manual development

Run `base-station stop` in WSL before starting a foreground copy.

From the Windows PC's WSL terminal, use the current Wi-Fi address:

```sh
ssh -o BatchMode=yes jschuve@192.168.1.105
cd ~/Engineering/Antenna_SDR_Base_-Station
source ../.station-env/bin/activate
python main.py
```

Open [Ethernet](http://169.254.203.244:5000/) or
[Wi-Fi](http://192.168.1.105:5000/) in Windows. Leave the SSH session open.
Press **Ctrl+C** to turn off the LEDs and stop. Start again with
`python main.py` in the same activated shell. Run only one copy.

To practice without driving LED pins, set `ADDRESS = None` and run
`GPIOZERO_PIN_FACTORY=mock python main.py` instead. CPU and RAM remain real.

### Fresh Raspberry Pi OS installation

Use a normal user with GPIO and I²C access. From the project directory under
`~/Engineering`, run once:

```sh
sudo apt update
sudo apt install python3-venv python3-flask python3-gpiozero python3-lgpio python3-psutil python3-smbus2 i2c-tools
python -m venv --system-site-packages ../.station-env
source ../.station-env/bin/activate
python -m pip install -r requirements.txt
```

### Enable the LCD only after confirming the voltage

The LCD worked at `0x27` on bus 1 with a 5 V supply. Pi-side SDA and SCL
voltages remain unverified. Check the pull-ups before using a direct connection.
The backlight is enabled in software. For other hardware, set `ADDRESS = None`
until you verify the wiring and address.

1. Enable I²C in `sudo raspi-config` under Interface Options if needed.
   Bus 1 is already enabled on this Pi.
2. With only the known backpack on bus 1 and the app stopped, run
   `i2cdetect -y 1 0x20 0x27` and `i2cdetect -y 1 0x38 0x3f`.
   These cover PCF8574 and PCF8574A. Avoid probing unrelated devices.
3. Identify the responding hex address. For example, a cell reading `3f`
   means set `ADDRESS = 0x3f` in lcd_control.py. If uncertain, leave it
   disabled. An ACK alone doesn't identify the chip or prove voltage safety.
4. Restart. Check contrast and backpack pin mapping if the screen stays blank.
   Check that Connect and Disconnect change the LCD screen. Verify each LED visually against the
   screen and page, then disconnect. GPIO readback cannot detect a burnt LED.

## How the files work together

* **main.py** sets indicator states, samples the system every second, schedules LCD
  changes, and serves Flask. A lock keeps screen writes and button actions
  from interrupting one another. Debug mode and automatic reload are disabled.
* **panel.html** loads the Pi controls on Connect and removes them on Disconnect.
* **templates/index.html** sends POST /heartbeat every second in the panel
  and POST /disconnect on exit. Direct visits poll GET /status. TX sends
  POST /toggle/red during an active connection. Each reply contains all
  three output states and the latest measurements. A failed request disables
  the buttons until the page reconnects.
* **led_control.py** maps colors to GPIO Zero LEDs. It provides turn_on,
  turn_off, toggle and is_on. Change PINS here if you rewire.
* **system_monitor.py** converts the Linux thermal sensor reading to °C and
  uses psutil for system-wide CPU and RAM percentages.
* **lcd_control.py** uses RPLCD over I²C. Rows are numbered 0 and 1.
  Padding replaces leftover characters without clearing between screens.
* **requirements.txt** lists Python dependencies. The environment reuses the
  Pi OS hardware packages.

## Trusted networking

This is a development server with no login or encryption. Use only on trusted
networks. Never forward port 5000. Flask listens on IPv4 and checks client
addresses against TRUSTED in main.py. Use Windows `ipconfig` to check the PC
addresses and `ip -br a` on the Pi to find the browser destination. If addresses
change, update TRUSTED with the **PC** addresses and restart the app.

The direct cable had link but no DHCP lease. A temporary NetworkManager
profile gave eth0 a link-local address without changing the Wi-Fi default
route. It disappears on reboot. To recreate it after reboot if needed:

```sh
sudo nmcli connection add save no type ethernet ifname eth0 con-name station-test ipv4.method link-local ipv4.never-default yes ipv6.method disabled connection.autoconnect no
sudo nmcli connection up station-test
ip -br a
```

To remove it while connected through Wi-Fi, run
`sudo nmcli connection delete station-test`. The original wired profile remains.

### USB-C Ethernet on this Pi 5

The Bookworm installation uses a separate station-usb service. It loads
the dwc2 peripheral overlay at runtime, creates an RNDIS device with Linux
configfs and runs a DHCP server restricted to usb0. It does not change
boot files, Wi-Fi, Ethernet or SSH. No gateway or DNS is offered.
The Pi uses 10.12.194.1/30 and Windows gets 10.12.194.2. Keep Internet
Connection Sharing off and IPv4 automatic on this adapter.

1. If changing the power connection, shut down the Pi cleanly first.
   Use a data-capable cable to the Pi's **USB-C** port. Verify adequate
   power for the [Pi 5](https://www.raspberrypi.com/products/raspberry-pi-5/)
   (5 V / 5 A recommended). If the PC port is insufficient, use the
   [externally powered hub arrangement described by Raspberry Pi](https://www.raspberrypi.com/news/usb-gadget-mode-in-raspberry-pi-os-ssh-over-usb/).
   Do not improvise dual supplies or unplug the running Pi's only power source.
2. Check Windows Device Manager for a USB Ethernet/RNDIS adapter. Run
   `ipconfig` to check for 10.12.194.2. The gadget advertises Microsoft
   RNDIS descriptors. Windows driver binding and DHCP require a physical test.
3. Reopen the desktop panel. Select **USB** and **Connect**. This uses
   http://10.12.194.1:5000/ and never falls back to Wi-Fi. **Disconnect**
   ends the control session and leaves USB networking and power alone.
   The panel works without Wi-Fi. Terminal service commands still use Wi-Fi SSH.
4. Troubleshoot over Wi-Fi SSH with `systemctl status station-usb`,
   `cat /sys/class/udc/*/state` and `ip -br addr show usb0`. A state of
   "not attached" means the Pi detects no USB host. Check the cable and port.
   To undo, run `sudo systemctl disable --now station-usb` over Wi-Fi.
   Reboot when convenient to clear the runtime overlay and virtual interface.

Already installed on this Pi. To reinstall on the same Bookworm setup with
NetworkManager, dnsmasq-base, configfs and Raspberry Pi overlay tools:

```sh
sudo install -m755 station-usb /usr/local/sbin/
sudo install -m644 station-usb.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now station-usb
```

Use only one gadget manager. Do not combine this service with g_ether or
rpi-usb-gadget. Refresh the Windows copy of panel.html after changes.

## Reinstall or disable startup

On the Pi, from a checkout containing station.service, run:

```sh
sudo install -m 644 station.service /etc/systemd/system/station.service
sudo systemctl daemon-reload
sudo systemctl enable --now station
```

Use `journalctl -u station` for logs. Use `sudo systemctl disable --now station`
to stop and disable startup. For LCD setup stop the service before probing,
edit the Pi's lcd_control.py, then run `base-station start` from WSL.
