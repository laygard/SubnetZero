-- The leaf blower hardly hurts, but it blows away players, grenades, weapons on the ground, loose things and banana peels.
local WEAPON = "fun:leaf_blower"
local RANGE, ANGLE = 9, 36         -- meters, degrees
local SPEED, MOST, LIFT = 3.2, 12, 1.1
local COLORS = { "#8a5a1e", "#b5772a", "#6f7a2c", "#a03f1c" }

local narrow = math.cos(math.rad(ANGLE / 2))
local breaths = {}                 -- by player id, for the leaves

game.on("WeaponFired", function(event)
    if event.weapon ~= WEAPON then return end
    local player = event.player
    local from, look = player:eye(), player:look()
    game.push { position = from, direction = look, range = RANGE, angle = ANGLE, speed = SPEED, most = MOST, lift = LIFT, owner = player }
    blow_peels(from, look, RANGE, narrow, 9)

    -- Every other time a leaf comes out, so that everybody sees the wind.
    local breath = (breaths[player.id] or 0) + 1
    breaths[player.id] = breath
    if breath % 2 == 0 then
        local function wind() return (math.random() - 0.5) * 3.5 end
        game.spawn {
            shape = "box", size = { 0.07, 0.012, 0.045 }, color = COLORS[math.random(#COLORS)], rotation = { math.random(360), math.random(360), 0 },
            position = { from.x + look.x * 0.9, from.y + look.y * 0.9 - 0.16, from.z + look.z * 0.9 },
            velocity = { look.x * 13 + wind(), look.y * 13 + wind() + 0.6, look.z * 13 + wind() }, gravity = 0.25, lifetime = 0.7,
        }
    end
end)

game.on("PlayerLeave", function(event) breaths[event.player.id] = nil end)
