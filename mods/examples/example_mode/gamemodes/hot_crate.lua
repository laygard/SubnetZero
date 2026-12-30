-- An own game mode: a glowing crate lies somewhere. Whoever touches it carries it and gets a point per second.
-- If the carrier dies, the crate falls down. Points are shown in the column for kills.
local GOAL = 60
local crate, carrier

local function show(text)
    for _, player in ipairs(game.players()) do player:hud("crate", text) end
end

local function drop(position)
    carrier = nil
    if crate and crate:exists() then crate:remove() end
    crate = game.spawn({ position = position, size = { 0.6, 0.6, 0.6 }, color = "#ff9020", gravity = 1, lifetime = 3600 })
    show("")
end

game.on("MatchStart", function()
    match.phase("running", match.setting("time_limit"))
    drop({ x = 0, y = 6, z = 0 })
end)

game.on("EntityTouched", function(event)
    if carrier or not event.player or not crate or not event.entity or event.entity.id ~= crate.id then return end
    carrier = event.player
    crate:remove()
    show(carrier:name() .. " >> " .. GOAL)
end)

game.on("PlayerDeath", function(event)
    if event.victim == carrier then
        local position = event.victim:position()
        position.y = position.y + 1
        drop(position)
    end
end)

game.on("PlayerLeave", function(event)
    if event.player == carrier then drop({ x = 0, y = 6, z = 0 }) end
end)

game.every(1, function()
    if not carrier or match.current_phase() ~= "running" then return end
    carrier:add_kills(1)
    if carrier:kills() >= GOAL then match.finish(carrier.id) end
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then match.finish(0) else match.restart() end
end)
