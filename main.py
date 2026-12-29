from threading import Lock, Thread
from time import monotonic, sleep

from flask import Flask, abort, render_template, request

import lcd_control as lcd
import led_control as leds
import system_monitor as monitor

# Windows PC addresses (Wi-Fi, direct Ethernet and USB). Edit if they change.
TRUSTED = {"127.0.0.1", "192.168.1.102", "169.254.204.37", "10.12.194.2"}
PANEL_TIMEOUT = 5
app = Flask(__name__)
hardware = Lock()
performance = {}
last_contact = None
panel_address = None
lcd_status = "Disabled — check wiring and set ADDRESS in lcd_control.py"



def sample():
    performance.update(cpu=monitor.cpu_usage(), temperature=monitor.cpu_temperature(),
                       ram=monitor.ram_usage())


def display():
    global lcd_status
    connected = last_contact is not None
    if lcd.ADDRESS is None:
        return
    try:
        if lcd.lcd is None:
            lcd.initialize()
        if connected:
            lcd.show_leds(leds.states())
        else:
            lcd.show_performance(**performance)
        screen = "GUI CONNECTED" if connected else "Performance"
        lcd_status = f"{screen} sent to {lcd.ADDRESS:#04x}"
    except OSError as error:
        lcd.lcd = None
        lcd_status = f"I²C failed at {lcd.ADDRESS:#04x} — {error}. Retrying."
        print(lcd_status)


def end_session():
    global last_contact, panel_address
    leds.turn_off("red")
    leds.turn_off("yellow")
    last_contact = panel_address = None


def expired():
    return last_contact is not None and monotonic() - last_contact >= PANEL_TIMEOUT


def update_screen():
    while True:
        sleep(1)
        with hardware:
            sample()
            # If the browser disappears without disconnecting, return to stats.
            if expired():
                end_session()
            if last_contact is None or lcd.lcd is None:
                display()


@app.before_request
def check_access():
    if request.remote_addr not in TRUSTED:
        abort(403)
    # Reject cross-site forms and requests sent from other web pages.
    if request.method == "POST" and request.headers.get("Origin") != request.host_url.rstrip("/"):
        abort(403)


@app.get("/")
def index():
    return render_template("index.html")


def current_status():
    return {"leds": leds.states(), **performance, "lcd": lcd_status,
            "connected": last_contact is not None}


@app.post("/heartbeat")
def heartbeat():
    global last_contact, panel_address
    with hardware:
        if expired() or panel_address != request.remote_addr:
            end_session()
        first_contact = last_contact is None
        panel_address = request.remote_addr
        last_contact = monotonic()
        if first_contact:
            leds.turn_on("yellow")
            display()
        return current_status()


@app.post("/disconnect")
def disconnect():
    with hardware:
        # Ignore a late disconnect from the previous network.
        if request.remote_addr == panel_address:
            end_session()
            display()
        return "", 204


@app.get("/status")
def status():
    with hardware:
        return current_status()


@app.post("/toggle/red")
def toggle_tx():
    global last_contact
    with hardware:
        if panel_address != request.remote_addr or expired():
            abort(409)
        leds.toggle("red")  # Indicator only. No radio is keyed.
        last_contact = monotonic()
        display()
        return current_status()


if __name__ == "__main__":
    try:
        leds.initialize()
        monitor.cpu_usage()  # Prime psutil's first measurement.
        sleep(0.2)
        sample()
        display()
        Thread(target=update_screen, daemon=True).start()
        app.run(host="0.0.0.0", port=5000, debug=False, use_reloader=False)
    finally:
        with hardware:
            leds.shutdown()
            lcd.clear()
