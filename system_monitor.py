from pathlib import Path

import psutil


def cpu_temperature():
    # Linux reports the Pi's CPU temperature in thousandths of a degree C.
    sensor = Path("/sys/class/thermal/thermal_zone0/temp")
    return round(int(sensor.read_text()) / 1000, 1)


def cpu_usage():
    return round(psutil.cpu_percent(interval=None))


def ram_usage():
    return round(psutil.virtual_memory().percent)
