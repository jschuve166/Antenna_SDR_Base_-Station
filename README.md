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

## Start from VS Code

In the configured Ubuntu (WSL) terminal, run `base-station` from any directory.
Open http://192.168.1.105:5000/ and leave that terminal open. Press Ctrl+C
there to stop. If the server is already running, the command prints the link
and exits. Stop the running copy in its original terminal.

The launcher uses SSH and the Pi's Python environment. It runs the files
already on the Pi. Local edits are not uploaded. On a fresh WSL installation
with SSH keys configured, run `./base-station` from this repository or link
it with `mkdir -p ~/.local/bin && ln -s "$PWD/base-station" ~/.local/bin/base-station`.

## Start on the configured Pi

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

To practice without driving LED pins, keep `ADDRESS = None` and run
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

1. Enable I²C in `sudo raspi-config` under Interface Options if needed.
   Bus 1 is already enabled on this Pi.
2. With only the known backpack on bus 1 and the app stopped, run
   `i2cdetect -y 1 0x20 0x27` and `i2cdetect -y 1 0x38 0x3f`.
   These cover PCF8574 and PCF8574A. Avoid probing unrelated devices.
3. Identify the responding hex address. For example, a cell reading `3f`
   means set `ADDRESS = 0x3f` in lcd_control.py. If uncertain, leave it
   disabled. An ACK alone doesn't identify the chip or prove voltage safety.
4. Restart. Check contrast and backpack pin mapping if the screen stays blank.
   The LCD alternates approximately every three seconds. A click immediately
   displays LED states for three seconds. Verify each LED visually against the
   screen and page, then turn it off. GPIO readback cannot detect a burnt LED.

## How the files work together

* **main.py** starts LEDs off, samples the system every second, schedules LCD
  changes, and serves Flask. A lock keeps screen writes and button actions
  from interrupting one another. Debug mode and automatic reload are disabled.
* **templates/index.html** polls GET /status every second. Clicking sends
  POST /toggle/red, /toggle/yellow or /toggle/green. Each reply contains all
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

### Future USB-C Ethernet

The installed Bookworm system has no active USB device controller and no
rpi-usb-gadget package candidate. No boot files or SSH settings were changed.
Use a spare Raspberry Pi OS **Trixie** card for testing. Keep the original
card and power supply for recovery. Set up and verify SSH over Wi-Fi first.

1. Follow the [official gadget instructions](https://github.com/raspberrypi/rpi-usb-gadget).
   On that Trixie installation run `sudo apt update`, `sudo apt install rpi-usb-gadget`,
   then `sudo rpi-usb-gadget on`. Shut down cleanly.
2. Use a **data-capable** cable from Windows to the Pi 5 USB-C power/data
   port. Verify the power arrangement first. The [Pi 5 specification](https://www.raspberrypi.com/products/raspberry-pi-5/)
   recommends 5 V / 5 A. Do not assume a PC port supplies that. If needed use
   the [externally powered hub arrangement recommended by Raspberry Pi](https://www.raspberrypi.com/news/usb-gadget-mode-in-raspberry-pi-os-ssh-over-usb/).
   Avoid improvised dual power feeds.
3. Check for a Windows RNDIS network adapter. Leave Internet Connection Sharing
   off for Pi shared mode. Check the adapter's IPv4 address in ipconfig, add
   that trusted PC address to TRUSTED, then start the same app on the Pi.
   Try http://10.12.194.1:5000/ after verifying the Pi address.
4. To undo, use Wi-Fi SSH or a local console, run `sudo rpi-usb-gadget off`
   and reboot. If unavailable, shut down, restore the original card and
   normal power, and reconnect over Wi-Fi.

## Optional startup

After hardware checks, save this as `/etc/systemd/system/station.service`
on the configured Pi. Stop any manual copy first.

```ini
[Unit]
Description=Pi base station
After=network.target

[Service]
User=jschuve
WorkingDirectory=/home/jschuve/Engineering/Antenna_SDR_Base_-Station
ExecStart=/home/jschuve/Engineering/.station-env/bin/python main.py
KillSignal=SIGINT

[Install]
WantedBy=multi-user.target
```

Run `sudo systemctl daemon-reload` and `sudo systemctl enable --now station`.
Check `journalctl -u station`. Return to manual use with
`sudo systemctl disable --now station`.
