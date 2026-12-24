-- Shooting range: no opponents, no end. Every hit on a target is shown with damage and distance,
-- targets come back by themselves and the ammunition never runs out.

local TARGETS = { ["base:target_person"] = true, ["base:target_steel"] = true }
local BACK_AFTER = 1.5
local NEW_SERIES = 2.5

local function weapon_name(id)
    local weapon = id and game.weapon(id)
    return weapon and weapon.name or "-"
end

local function show(player)
    local series = player.data.series
    if not series then return end
    local seconds = series.last - series.first
    local rate = seconds > 0.05 and math.floor(series.damage / seconds + 0.5) or 0
    player:hud("range_hit", "range.hit|" .. series.shot .. "|" .. string.format("%.1f", series.distance) .. "|" .. weapon_name(series.weapon))
    player:hud("range_series", "range.series|" .. series.hits .. "|" .. series.damage .. "|" .. rate)
end

game.on("MatchStart", function()
    match.goal(0)
    match.phase("running", 0)
end)

game.on("DecorDamage", function(event)
    local player = event.player
    if not player or not TARGETS[event.type] then return end
    local now = game.time()
    local series = player.data.series
    if not series or now - series.last > NEW_SERIES or series.weapon ~= event.weapon then
        series = { first = now, last = 0, hits = 0, damage = 0, shot = 0, weapon = event.weapon }
        player.data.series = series
    end
    local from, to = player:position(), event.position
    series.distance = math.sqrt((from.x - to.x) ^ 2 + (from.z - to.z) ^ 2)
    -- All pellets of one shot arrive at the same moment.
    if now == series.last then
        series.shot = series.shot + math.floor(event.damage + 0.5)
    else
        series.shot = math.floor(event.damage + 0.5)
        series.hits = series.hits + 1
    end
    series.last = now
    series.damage = series.damage + math.floor(event.damage + 0.5)
    show(player)
end)

game.on("DecorBroken", function(event)
    local id = event.id
    if TARGETS[event.type] and event.player then event.player:notice("range.down") end
    game.after(BACK_AFTER, function() game.restore_decor(id) end)
end)

-- Nobody gets hurt by standing in the way.
game.on("PlayerDamage", function(event) event.cancel = true end)

game.every(1, function()
    for _, player in ipairs(game.players()) do
        if player:alive() then player:refill() end
    end
end)
