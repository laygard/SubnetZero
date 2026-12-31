-- Power-ups and curses that float over the ground in every mode. The host sets how many with the rule "power_ups", 0 means none.
-- Good ones sit in a round cage of bright metal, bad ones in a black one with thorns. About half of them show a question mark
-- instead: what is inside is drawn by lot when somebody takes it. The funny curses only come out of those, because nobody would
-- take them otherwise. A shot or an explosion destroys all of them. Whatever nobody takes moves on after a while, otherwise those in
-- quiet corners would pile up and float at the same places for the whole match.
local COMES_BACK = { 5, 15 }  -- seconds, by lot
local STAYS = { 20, 45 }      -- seconds in one place, by lot
local NOT_FROM = 8      -- meters: does not vanish right in front of somebody
local WAITS = 30        -- but in this many seconds the distance shrinks to nothing, otherwise it would stay for ever in a busy place
local CHOICES = 4       -- so many places are drawn for each one, the most remote from the others wins
local REMEMBERED = 20   -- so many earlier places count as well
local STOREY = 3        -- a meter up or down counts as much as so many on the ground
local FROM_STARTS = 4   -- meters to somebody who has just started
local APART = 4         -- meters between two of them, at least
local HIGH = 1.05       -- meters from the ground to the middle
local SIZE = 0.8
local BAD_SHARE = 0.4
local RANDOM_SHARE = 0.5
local CLUCK = 0.9       -- seconds between two sounds of a hen
local BOT_SEES = 9      -- meters in which bots fetch good ones
local QUIET = { result = true, round_end = true, waiting = true }

local items = {}
local coming_back = 0
local earlier = {}      -- the last places, the newest at the end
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
-- Hens cannot use weapons. They bump into walls like the figure, so even the giant one fits through every door.
-- No black one: seen from behind, as its player does, it is only a dark spot.
local HENS = { "white", "brown" }
local FUNNY = {
    { name = "hen", color = "#ffe14d", icon = "chicken", hen = 1.3, speed = 1.5, jump = 1.25, gravity = 0.6, share = 0.8 },
    { name = "giant_hen", color = "#ffe14d", icon = "chicken", hen = 5.2, speed = 1.6, jump = 1.25, gravity = 0.6, taken = 0.5, share = 0.8 },
    { name = "turbo", color = "#ff3cd2", icon = "speed", speed = 2.8, grip = 0.6 },
    { name = "slippery", color = "#ff3cd2", icon = "ice", grip = 0.05 },
    { name = "hopping", color = "#ff3cd2", icon = "hop", hopping = true, share = 0.8 },
    { name = "target", color = "#ff3cd2", icon = "target", marked = true },
}
for _, kind in ipairs(GOOD) do kind.good = true end
local RANDOM = { random = true, name = "random", color = "#c9a2ff" }

local hens = {}         -- by player id: how large
local marked = {}       -- by player id: true

local function feathers(player, count)
    local place, large = player:position(), hens[player.id] or 1
    for _ = 1, count do
        local angle = math.random() * 6.28
        game.spawn {
            position = { place.x, place.y + 0.3 * large, place.z }, size = { 0.08, 0.05, 0.08 }, model = "assets/props/feather.glb",
            rotation = { math.random(-40, 40), math.random(0, 359), math.random(-40, 40) }, gravity = 0.09, lifetime = 1.6 + math.random(),
            velocity = { math.cos(angle) * 1.3, 0.7 + math.random() * 1.2, math.sin(angle) * 1.3 },
        }
    end
end

local function cluck(player, loud)
    local place = player:position()
    local file = (loud or math.random() < 0.3) and "cackle_" .. math.random(4) or "cluck_" .. math.random(5)
    game.sound("assets/sounds/chicken_" .. file .. ".ogg", { place.x, place.y + 0.4, place.z }, hens[player.id] == 1.3 and 28 or 45)
end

--- Good and bad ones have the same chance. Whoever is disguised already cannot become a hen.
local function draw_lot(player)
    local list = {}
    if math.random() < 0.5 then
        list = GOOD
    else
        for _, kinds in ipairs { BAD, FUNNY } do
            for _, kind in ipairs(kinds) do
                if not (kind.hen and player:disguised()) then list[#list + 1] = kind end
            end
        end
    end
    return list[math.random(#list)]
end

local function give(player, kind)
    if kind.random then kind = draw_lot(player) end
    player:effect(kind.name, {
        seconds = match.setting("power_up_time") * (kind.share or 1), label = "power." .. kind.name, icon = kind.icon, color = kind.color,
        taken = kind.taken, heal = kind.heal, speed = kind.speed, jump = kind.jump, damage = kind.damage,
        inverted = kind.inverted, single_shot = kind.single_shot, spread = kind.spread, gravity = kind.gravity, grip = kind.grip, hopping = kind.hopping,
        unarmed = kind.hen ~= nil,
        form = kind.hen and {
            model = "assets/props/chicken_" .. HENS[math.random(#HENS)] .. ".glb", scale = kind.hen, size = { 0.32 * kind.hen, 0.44 * kind.hen, 0.32 * kind.hen },
        } or nil,
    })
    if kind.hen then
        hens[player.id] = kind.hen
        feathers(player, 9)
        cluck(player, true)
    end
    if kind.marked then
        marked[player.id] = true
        game.marker("target_" .. player.id, { player = player, color = kind.color, label = "power.target_here" })
    end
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

local function is_somebody_near(place, meters)
    for _, player in ipairs(game.players()) do
        if player:alive() and distance(player:position(), place) < meters then return true end
    end
    return false
end

local function is_free(place)
    for _, item in ipairs(items) do
        if distance(item.place, place) < APART then return false end
    end
    return not is_somebody_near(place, FROM_STARTS)
end

--- Meters to the closest one, or to where one was a short time ago. Those count half.
local function remoteness(place)
    local nearest = 1000
    local function compare(other, factor)
        local x, y, z = other.x - place.x, (other.y - place.y) * STOREY, other.z - place.z
        nearest = math.min(nearest, math.sqrt(x * x + y * y + z * z) * factor)
    end
    for _, item in ipairs(items) do compare(item.place, 1) end
    for _, other in ipairs(earlier) do compare(other, 2) end
    return nearest
end

--- By lot, but rather where there is nothing yet.
local function draw_place()
    local best, most = nil, -1
    for _, place in ipairs(game.places(CHOICES, 0)) do
        local far = is_free(place) and remoteness(place) or -1
        if far > most then best, most = place, far end
    end
    return best
end

local function lay(count)
    for _ = 1, count do
        local place = draw_place()
        if place then
            local list = math.random() < BAD_SHARE and BAD or GOOD
            local kind = math.random() < RANDOM_SHARE and RANDOM or list[math.random(#list)]
            local entity = game.spawn {
                position = { place.x, place.y + HIGH, place.z }, size = { SIZE, SIZE, SIZE }, model = "assets/props/power_" .. kind.name .. ".glb",
                color = kind.color, hovers = true, senses = 0.1, lifetime = 3600,
            }
            if not entity then return end
            items[#items + 1] = { entity = entity, kind = kind, place = place, leaves = game.time() + math.random(STAYS[1], STAYS[2]) }
            earlier[#earlier + 1] = place
            if #earlier > REMEMBERED then table.remove(earlier, 1) end
        end
    end
end

local function take_away(index)
    local item = table.remove(items, index)
    item.entity:remove()
    coming_back = coming_back + 1
    local current = round
    game.after(math.random(COMES_BACK[1], COMES_BACK[2]), function()
        if round == current then coming_back = coming_back - 1 end
    end)
    return item
end

game.every(1, function()
    for i = #items, 1, -1 do
        local item = items[i]
        if not item.entity:exists() then
            table.remove(items, i)
        elseif game.time() >= item.leaves and not is_somebody_near(item.place, NOT_FROM * (1 - (game.time() - item.leaves) / WAITS)) then
            item.entity:remove()
            table.remove(items, i)
        end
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
        earlier = {}
        next_detour = {}
    end
end)

local function find(entity)
    -- Objects of other mods come without one.
    if not entity then return end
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
    game.sound("assets/sounds/" .. ((item.kind.good or item.kind.random) and "break_glass.wav" or "break_metal.wav"), item.place, 35)
    -- A few splinters in its color.
    for i = 1, 5 do
        local angle = math.random() * 6.28
        game.spawn {
            position = { item.place.x, item.place.y + HIGH, item.place.z }, size = { 0.07, 0.07, 0.07 }, color = item.kind.color, gravity = 1, bounce = 0.4,
            velocity = { math.cos(angle) * 2.5, 2 + math.random() * 2, math.sin(angle) * 2.5 }, lifetime = 1.5,
        }
    end
end)

-- ---------- While they last ----------

game.every(CLUCK, function()
    for id in pairs(hens) do
        local player = game.player(id)
        if player and player:alive() and (player:effect_left("hen") > 0 or player:effect_left("giant_hen") > 0) then
            cluck(player)
        else
            hens[id] = nil
        end
    end
end)

game.every(0.2, function()
    for id in pairs(marked) do
        local player = game.player(id)
        if not (player and player:alive() and player:effect_left("target") > 0) then
            marked[id] = nil
            game.marker("target_" .. id, nil)
        end
    end
end)

game.on("PlayerDamage", function(event)
    if hens[event.victim.id] and event.weapon then feathers(event.victim, 3) end
end)

-- ---------- Bots ----------

local function is_useful(bot, kind)
    -- Curious, but not every time.
    if kind.random then return math.random() < 0.3 end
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
            -- Only what it can see. There is no way to look at a thing it stands on.
            if best and nearest > 0.1 and not game.raycast({ from.x, from.y + 1.2, from.z }, { best.place.x - from.x, best.place.y - from.y, best.place.z - from.z }, math.max(nearest - 0.3, 0.1), bot).hit then
                bot:detour(best.place, 4)
                next_detour[bot.id] = game.time() + 8
            end
        end
    end
end)
