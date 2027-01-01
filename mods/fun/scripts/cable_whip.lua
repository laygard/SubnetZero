-- The network cable catches whoever it hits and pulls them in. Without an opponent it fetches weapons from the ground.
local WEAPON = "fun:cable_whip"
local RANGE = 9
local COLOR = "#2f7de0"
local PIECES = 7

-- A cable that still swings, drawn in short straight pieces.
local function draw(from, to)
    local x, y, z = to.x - from.x, to.y - from.y, to.z - from.z
    local flat = math.max(0.01, math.sqrt(x * x + z * z))
    local side_x, side_z = -z / flat, x / flat
    local last, turn = from, math.random() * 6.28
    for i = 1, PIECES do
        local t = i / PIECES
        local swing = 0.28 * math.sin(math.pi * t)
        local a, b = swing * math.sin(turn + t * 9), swing * math.cos(turn + t * 7)
        local here = { x = from.x + x * t + side_x * a, y = from.y + y * t + b, z = from.z + z * t + side_z * a }
        game.line(last, here, COLOR, 0.22)
        last = here
    end
end

local function hand_of(player)
    local eye, look = player:eye(), player:look()
    local flat = math.max(0.01, math.sqrt(look.x * look.x + look.z * look.z))
    return { x = eye.x + look.x * 0.5 - look.z / flat * 0.25, y = eye.y + look.y * 0.5 - 0.22, z = eye.z + look.z * 0.5 + look.x / flat * 0.25 }
end

game.on("WeaponFired", function(event)
    if event.weapon ~= WEAPON then return end
    local player = event.player
    local eye, look = player:eye(), player:look()
    local target = game.raycast(eye, look, RANGE, player)
    draw(hand_of(player), target.position)
    if not target.player then
        game.push { position = eye, direction = look, range = RANGE, angle = 16, speed = -13, lift = 3.6, players = false, owner = player }
    end
end)

-- Only comes for hits that count, so nobody pulls protected players or the own team.
game.on("PlayerDamage", function(event)
    if event.weapon ~= WEAPON or not event.attacker or event.attacker.id == event.victim.id then return end
    local victim = event.victim
    local from, to = victim:position(), event.attacker:position()
    local x, y, z = to.x - from.x, to.y - from.y, to.z - from.z
    local flat = math.sqrt(x * x + z * z)
    if flat < 1.6 then return end
    local speed = math.min(15, 3 + (flat - 1.2) * 1.9) / flat
    victim:set_velocity { x = x * speed, y = math.max(3.2, math.min(8, 3.2 + y * 1.6)), z = z * speed }
end)
