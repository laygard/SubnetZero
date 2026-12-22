-- A grappling hook: hold the key to be pulled towards the place you look at.
local RANGE, SPEED, COOLDOWN = 35, 15, 2

local action = game.action("hook", "action.example_grapple", "E")

local function release(player)
    local data = player.data
    if not data.hook then return end
    data.hook = nil
    data.ready_at = game.time() + COOLDOWN
    player:set_movement({ gravity = 1 })
end

game.on("ActionPressed", function(event)
    local player = event.player
    if event.action ~= action or not player:alive() then return end
    if game.time() < (player.data.ready_at or 0) then return end

    local eye, look = player:eye(), player:look()
    local target = game.raycast(eye, look, RANGE, player)
    if target.hit then
        player.data.hook = target.position
        player:set_movement({ gravity = 0 })
    end
end)

game.on("ActionReleased", function(event)
    if event.action == action then release(event.player) end
end)

game.on("PlayerSpawn", function(event)
    event.player.data.hook = nil
    event.player.data.ready_at = 0
end)

game.on("PlayerDeath", function(event) release(event.victim) end)

-- 20 times per second are enough: in between the player simply keeps the speed.
game.every(0.05, function()
    for _, player in ipairs(game.players()) do
        local hook = player.data.hook
        if hook then
            local from = player:position()
            from.y = from.y + 1
            local x, y, z = hook.x - from.x, hook.y - from.y, hook.z - from.z
            local distance = math.sqrt(x * x + y * y + z * z)
            if distance < 1.5 then
                release(player)
            else
                local factor = SPEED / distance
                player:set_velocity({ x = x * factor, y = y * factor, z = z * factor })
                game.line(from, hook, "#d8d0b8", 0.06)
            end
        end
    end
end)
