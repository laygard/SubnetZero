-- Power-ups and curses that float over the ground in every mode. The host sets how many with the rule "power_ups", 0 means none.
-- Good ones sit in a round cage of bright metal, bad ones in a black one with thorns. A shot or an explosion destroys them.
local COMES_BACK = 10   -- seconds
local FROM_STARTS = 4   -- meters to somebody who has just started
local APART = 8         -- meters between two of them
local HIGH = 1.05       -- meters from the ground to the middle
local SIZE = 0.8
local BAD_SHARE = 0.4
local BOT_SEES = 9      -- meters in which bots fetch good ones
local QUIET = { result = true, round_end = true, waiting = true }

local items = {}
local coming_back = 0
local round = 0
local next_detour = {}  -- by player id: when a bot may think of the next one

local function distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(x * x + y * y + z * z)
end

local function wanted()
    return QUIET[match.current_phase()] and 0 or math.floor(match.setting("power_ups") or 0)
end

-- "share" is the part of the time the host has set. The values are those of player:effect.
local GOOD = {
    { name = "shield", color = "#22c8ff", icon = "shield", taken = 0.4 },
    { name = "health", color = "#3cff5a", icon = "health", heal = 12, share = 0.7 },
    { name = "speed", color = "#ffc61a", icon = "speed", speed = 1.45, jump = 1.1 },
    { name = "damage", color = "#ff5a1e", icon = "damage", damage = 1.8 },
}
local BAD = {
    { name = "inverted", color = "#ff3cd2", icon = "inverted", inverted = true, share = 0.6 },
    { name = "single_shot", color = "#ff3cd2", icon = "bullet", single_shot = true },
    { name = "spread", color = "#ff3cd2", icon = "spread", spread = 11 },
}
for _, kind in ipairs(GOOD) do kind.good = true end

local function give(player, kind)
    player:effect(kind.name, {
        seconds = match.setting("power_up_time") * (kind.share or 1), label = "power." .. kind.name, icon = kind.icon, color = kind.color,
        taken = kind.taken, heal = kind.heal, speed = kind.speed, jump = kind.jump, damage = kind.damage,
        inverted = kind.inverted, single_shot = kind.single_shot, spread = kind.spread,
    })
    player:notice("power.got_" .. kind.name)
    player:sound(kind.good and "assets/sounds/level_up.wav" or "assets/sounds/level_down.wav", 0.8)
end

-- ---------- Where they are ----------

local function clear()
    for _, item in ipairs(items) do
        if item.entity:exists() then item.entity:remove() end
    end
    items = {}
end

local function is_free(place)
    for _, item in ipairs(items) do
        if distance(item.place, place) < APART * 0.5 then return false end
    end
    for _, player in ipairs(game.players()) do
        if player:alive() and distance(player:position(), place) < FROM_STARTS then return false end
    end
    return true
end

local function lay(count)
    for _, place in ipairs(game.places(count * 2, APART)) do
        if count > 0 and is_free(place) then
            local list = math.random() < BAD_SHARE and BAD or GOOD
            local kind = list[math.random(#list)]
            local entity = game.spawn {
                position = { place.x, place.y + HIGH, place.z }, size = { SIZE, SIZE, SIZE }, model = "assets/props/power_" .. kind.name .. ".glb",
                color = kind.color, hovers = true, senses = 0.1, lifetime = 3600,
            }
            if not entity then return end
            items[#items + 1] = { entity = entity, kind = kind, place = place }
            count = count - 1
        end
    end
end

local function take_away(index)
    local item = table.remove(items, index)
    item.entity:remove()
    coming_back = coming_back + 1
    local current = round
    game.after(COMES_BACK, function()
        if round == current then coming_back = coming_back - 1 end
    end)
    return item
end

game.every(1, function()
    for i = #items, 1, -1 do
        if not items[i].entity:exists() then table.remove(items, i) end
    end
    local missing = wanted() - #items - coming_back
    if wanted() == 0 then
        if #items > 0 then clear() end
    elseif missing > 0 then
        lay(missing)
    end
end)

game.on("PhaseChanged", function(event)
    if QUIET[event.phase] then
        clear()
        coming_back = 0
        round = round + 1
        next_detour = {}
    end
end)

local function find(entity)
    for i, item in ipairs(items) do
        if item.entity.id == entity.id then return i end
    end
end

game.on("EntityTouched", function(event)
    local index = event.player and event.player:alive() and find(event.entity)
    if index then give(event.player, take_away(index).kind) end
end)

game.on("EntityAlarmed", function(event)
    local index = event.hit and find(event.entity)
    if not index then return end
    local item = take_away(index)
    game.sound("assets/sounds/" .. (item.kind.good and "break_glass.wav" or "break_metal.wav"), item.place, 35)
    -- A few splinters in its color.
    for i = 1, 5 do
        local angle = math.random() * 6.28
        game.spawn {
            position = { item.place.x, item.place.y + HIGH, item.place.z }, size = { 0.07, 0.07, 0.07 }, color = item.kind.color, gravity = 1, bounce = 0.4,
            velocity = { math.cos(angle) * 2.5, 2 + math.random() * 2, math.sin(angle) * 2.5 }, lifetime = 1.5,
        }
    end
end)

-- ---------- Bots ----------

local function is_useful(bot, kind)
    return kind.good and bot:effect_left(kind.name) < 2 and (kind.name ~= "health" or bot:health() < match.setting("max_health") * 0.8)
end

game.every(0.5, function()
    if #items == 0 then return end
    for _, bot in ipairs(game.players()) do
        if bot:is_bot() and bot:alive() and (next_detour[bot.id] or 0) <= game.time() then
            local from, best, nearest = bot:position(), nil, BOT_SEES
            for _, item in ipairs(items) do
                local far = distance(from, item.place)
                if far < nearest and math.abs(from.y - item.place.y) < 1.5 and is_useful(bot, item.kind) then
                    best, nearest = item, far
                end
            end
            -- Only what it can see.
            if best and not game.raycast({ from.x, from.y + 1.2, from.z }, { best.place.x - from.x, best.place.y - from.y, best.place.z - from.z }, math.max(nearest - 0.3, 0.1), bot).hit then
                bot:detour(best.place, 4)
                next_detour[bot.id] = game.time() + 8
            end
        end
    end
end)
