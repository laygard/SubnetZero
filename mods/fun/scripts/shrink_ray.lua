-- Whoever is hit by the shrink ray is tiny for a while and squeaks.
local WEAPON = "fun:shrink_ray"
local SECONDS, SIZE = 10, 0.35
local PAUSE = 1.9         -- seconds between two squeaks
local BEAM = "#f03cff"

local tiny = {}           -- by player id: when the next squeak comes

local function squeak(player)
    local place = player:position()
    game.sound("assets/squeak_" .. math.random(4) .. ".wav", { place.x, place.y + 0.5, place.z }, 25)
end

game.on("WeaponFired", function(event)
    if event.weapon ~= WEAPON then return end
    local player = event.player
    local eye, look = player:eye(), player:look()
    local target = game.raycast(eye, look, 45, player)
    -- From the muzzle, which is below and to the right of the eye.
    local muzzle = { x = eye.x + look.x * 0.6 - look.z * 0.15, y = eye.y + look.y * 0.6 - 0.14, z = eye.z + look.z * 0.6 + look.x * 0.15 }
    game.line(muzzle, target.position, BEAM, 0.18)
end)

game.on("PlayerDamage", function(event)
    if event.weapon ~= WEAPON then return end
    local victim = event.victim
    local before = victim:effect_left("shrunk") > 0
    victim:effect("shrunk", { seconds = SECONDS, label = "fun.shrunk", icon = "small", color = BEAM, size = SIZE, speed = 1.1, damage = 0.6 })
    if before then return end
    local place = victim:position()
    game.sound("assets/shrink.wav", { place.x, place.y + 1, place.z }, 30)
    tiny[victim.id] = game.time() + 0.7
    if event.attacker and event.attacker.id ~= victim.id then event.attacker:notice("fun.did_shrink|" .. victim:name()) end
end)

game.every(0.2, function()
    for id, due in pairs(tiny) do
        local player = game.player(id)
        if not player or not player:alive() or player:effect_left("shrunk") <= 0 then
            tiny[id] = nil
        elseif game.time() >= due then
            tiny[id] = game.time() + PAUSE * (0.7 + math.random() * 0.6)
            squeak(player)
        end
    end
end)
