"""What stands in the rooms, see furnish.py.

Positions are (x, y, z) of the map, y is the ground below the thing. Turn 0 looks north (-Z), 90 west, 180 south, -90 east.
Every room tells who uses it: things lie where somebody left them, not in a grid.
"""
import math

NORTH, WEST, SOUTH, EAST = 0, 90, 180, -90


class Furnished:
    """area: (low, high), everything that decor.py and details.py have put there is replaced."""

    def __init__(self, name, low, high):
        self.name, self.area, self.fixed, self.loose = name, (low, high), [], []

    def fix(self, model, position, yaw=0, scale=1.0, folder="rooms"):
        """model: file, or "file/part"."""
        file, _, part = model.partition("/")
        self.fixed.append((f"assets/{folder}/{file}.glb", part, position, yaw, scale))

    def prop(self, model, position, yaw=0, scale=1.0):
        """A thing from assets/props that nobody can break here."""
        self.fix(model, position, yaw, scale, "props")

    def put(self, kind, position, yaw=0):
        self.loose.append((kind, position, yaw))

    def group(self, origin, yaw, *things):
        """things: (kind, right, up, front, turn) seen from somebody who stands in front of the group and looks at it."""
        s, c = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
        for kind, right, up, front, turn in things:
            # Its front is -Z, so what is right for the viewer is -X of the group
            x, z = -right, -front
            self.put(kind, (origin[0] + x * c + z * s, origin[1] + up, origin[2] - x * s + z * c), (yaw + turn + 180) % 360 - 180)


def fischerdorf():
    church = Furnished("church", (0.3, 3.1, -25.7), (9.7, 9.4, -21.3))
    y = 3.2
    for x in (1.85, 3.25):
        church.fix("church/bench", (x, y, -23.9), EAST)
    church.fix("church/altar", (7.0, y, -24.2), WEST)
    church.fix("church/book", (7.02, y + 1.098, -24.2), EAST)
    church.put("candle_brass", (7.12, y + 1.1, -24.68), 20)
    church.put("candle_brass", (6.9, y + 1.1, -23.73), 70)
    church.put("goblet", (6.72, y + 1.1, -23.95), 0)
    # Flowers in tall vases beside the altar
    for x, z, turn in ((6.1, -25.2, 30), (7.95, -25.3, 200)):
        church.prop("vase_blue", (x, y, z), turn)
        church.fix("church/flowers", (x, y + 0.3, z), turn, 1.35)
    church.fix("church/cross", (7.0, y + 2.05, -25.7), SOUTH, 1.35)
    church.prop("candle_brass", (6.6, y + 1.6, -25.63), 0, 0.8)
    church.prop("candle_brass", (7.4, y + 1.6, -25.63), 45, 0.8)
    church.fix("church/plinth", (9.25, y, -25.25))
    church.prop("statue", (9.25, y + 0.8, -25.25), 135, 0.8)
    church.fix("church/candles", (4.6, y, -25.7), SOUTH)
    church.fix("carpet_red/floor", (5.0, y + 0.02, -23.3), 88, 0.95)
    church.fix("chandelier_iron", (2.6, 7.2, -23.5), 20, 1.75)
    church.fix("chandelier_iron", (7.2, 7.2, -23.5), 50, 1.75)
    for x, up, scale in ((1.9, 1.55, 1.9), (5.6, 2.3, 1.5)):
        church.prop("painting", (x, y + up, -25.7), SOUTH, scale)
    # The sacristan has left candles and books on the chest
    church.put("commode", (8.2, y, -21.6), NORTH)
    church.group((8.2, y + 1.03, -21.6), NORTH, ("candelabrum", -0.28, 0, 0, 10), ("books_pile", 0.22, 0, 0.02, 24))
    church.put("chair_gothic", (9.3, y, -23.9), 95)
    church.put("broom", (0.6, y, -21.5), -4)
    church.put("basket_lid", (0.62, y, -25.35), 100)
    return [church]


ROOMS = {"fischerdorf": fischerdorf()}
