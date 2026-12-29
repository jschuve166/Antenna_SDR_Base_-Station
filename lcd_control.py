from RPLCD.i2c import CharLCD

# Leave disabled until the wiring and the backpack address are verified.
ADDRESS = 0x27  # Detected on this Pi. Set to None to disable.
BUS = 1  # SDA = BCM 2, SCL = BCM 3
COLUMNS = 16
ROWS = 2
lcd = None


def initialize():
    global lcd
    if ADDRESS is None:
        print("LCD disabled. Check wiring and set ADDRESS in lcd_control.py.")
        return
    lcd = CharLCD("PCF8574", ADDRESS, port=BUS, cols=COLUMNS, rows=ROWS,
                  backlight_enabled=True, auto_linebreaks=False)


def write_row(row, text):
    if lcd is not None:
        lcd.cursor_pos = (row, 0)
        # Pad over old characters. Clearing between screens causes flicker.
        lcd.write_string(text[:COLUMNS].ljust(COLUMNS))


def clear():
    if lcd is not None:
        lcd.clear()


def show_performance(cpu, temperature, ram):
    write_row(0, f"CPU:{cpu:3}%  {temperature:.1f}C")
    write_row(1, f"RAM:{ram:3}%")


def show_leds(states):
    labels = []
    for color in ("red", "yellow", "green"):
        status = "ON" if states[color] else "OFF"
        labels.append(f"{color[0].upper()}:{status}")
    # All three OFF labels with spaces would take 17 columns.
    write_row(0, " ".join(labels) if any(states.values()) else "R Y G: ALL OFF")
    write_row(1, "GUI CONNECTED")
