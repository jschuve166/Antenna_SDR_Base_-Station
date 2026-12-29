from threading import Lock, Thread
from time import monotonic, sleep

from flask import Flask, abort, render_template, request

import lcd_control as lcd
import led_control as leds
import system_monitor as monitor

# Windows PC addresses (Wi-Fi and direct Ethernet). Edit if they change.
TRUSTED = {"127.0.0.1", "192.168.1.102", "169.254.204.37"}
SCREEN_SECONDS = 3
app = Flask(__name__)
hardware = Lock()
performance = {}
showing_leds = False
next_screen = 0


def sample():
    performance.update(cpu=monitor.cpu_usage(), temperature=monitor.cpu_temperature(),
                       ram=monitor.ram_usage())


def display(led_screen):
    global showing_leds, next_screen
    showing_leds = led_screen
    next_screen = monotonic() + SCREEN_SECONDS
    try:
        if showing_leds:
            lcd.show_leds(leds.states())
        else:
            lcd.show_performance(**performance)
    except OSError as error:
        print("LCD write failed:", error)


def update_screen():
    next_sample = monotonic() + 1
    while True:
        sleep(0.25)
        with hardware:
            if monotonic() >= next_sample:
                sample()
                next_sample = monotonic() + 1
            if monotonic() >= next_screen:
                display(not showing_leds)


@app.before_request
def check_access():
    if request.remote_addr not in TRUSTED:
        abort(403)
    # Reject cross-site forms and requests sent from other web pages.
    if request.method == "POST" and request.headers.get("Origin") != request.host_url.rstrip("/"):
        abort(403)


@app.get("/")
def index():
    return render_template("index.html", colors=leds.PINS)


@app.get("/status")
def status():
    with hardware:
        return {"leds": leds.states(), **performance}


@app.post("/toggle/<color>")
def toggle(color):
    if color not in leds.PINS:
        abort(404)
    with hardware:
        leds.toggle(color)
        display(True)  # Show the new outputs immediately for three seconds.
        return {"leds": leds.states(), **performance}


if __name__ == "__main__":
    try:
        leds.initialize()
        lcd.initialize()
        monitor.cpu_usage()  # Prime psutil's first measurement.
        sleep(0.2)
        sample()
        display(False)
        Thread(target=update_screen, daemon=True).start()
        app.run(host="0.0.0.0", port=5000, debug=False, use_reloader=False)
    finally:
        with hardware:
            leds.shutdown()
            lcd.clear()
