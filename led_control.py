from gpiozero import LED

# BCM GPIO numbers. Each pin drives an LED through its own resistor to ground.
PINS = {"red": 23, "yellow": 24, "green": 25}
leds = {}


def initialize():
    for color, pin in PINS.items():
        leds[color] = LED(pin, initial_value=False)
    turn_on("green")  # Software is running.


def turn_on(color):
    leds[color].on()


def turn_off(color):
    leds[color].off()


def toggle(color):
    leds[color].toggle()


def is_on(color):
    # Read the GPIO output, not the last button click.
    return leds[color].is_lit


def states():
    return {color: is_on(color) for color in PINS}


def shutdown():
    for color, led in leds.items():
        turn_off(color)
        led.close()
