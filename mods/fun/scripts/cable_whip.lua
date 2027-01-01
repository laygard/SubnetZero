-- The network cable catches whoever it hits and pulls them in. Without an opponent it fetches weapons from the ground.
local WEAPON = "fun:cable_whip"
local RANGE = 9
local CRACK = 0.25        -- seconds after the click: the game shows the cable arriving at this moment

game.on("WeaponFired", function(event)
    if event.weapon ~= WEAPON then return end
    local player = event.player
    local eye, look = player:eye(), player:look()
    if game.raycast(eye, look, RANGE, player).player then return end
    game.after(CRACK, function()
        game.push { position = eye, direction = look, range = RANGE, angle = 16, speed = -13, lift = 3.6, players = false, owner = player }
    end)
end)

-- Only comes for hits that count, so nobody pulls protected players or the own team.
game.on("PlayerDamage", function(event)
    if event.weapon ~= WEAPON or not event.attacker or event.attacker.id == event.victim.id then return end
    local victim, attacker = event.victim, event.attacker
    game.after(CRACK, function()
        if not victim:alive() then return end
        local from, to = victim:position(), attacker:position()
        local x, y, z = to.x - from.x, to.y - from.y, to.z - from.z
        local flat = math.sqrt(x * x + z * z)
        if flat < 1.6 then return end
        local speed = math.min(15, 3 + (flat - 1.2) * 1.9) / flat
        victim:set_velocity { x = x * speed, y = math.max(3.2, math.min(8, 3.2 + y * 1.6)), z = z * speed }
    end)
end)
