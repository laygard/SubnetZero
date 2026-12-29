-- Power-ups and curses that float around on the map in every mode. The host sets how many with the rule "power_ups", 0 means none.
-- What they do is part of the game ("player:effect"). Whoever does not want somebody else to get one shoots it to pieces.
local COMES_BACK = 15   -- seconds
local FROM_STARTS = 6   -- meters between one of them and somebody who has just started
local APART = 9         -- meters between two of them
local HEIGHT = 0.95     -- of the middle above the ground
local SIZE = { 0.6, 0.62, 0.6 }
local BOT_WAY = 10      -- meters that a bot goes for a good one
local QUIET = { result = true, round_end = true, waiting = true }

local KINDS = {
    { effect = "overheal", seconds = 30, color = "#3fe06a", good = true },
    { effect = "armor", seconds = 30, color = "#4a86ff", good = true },
    { effect = "haste", seconds = 12, color = "#ffc21f", good = true },
    { effect = "strength", seconds = 12, color = "#ff5a1f", good = true },
    { effect = "one_shot", seconds = 12, color = "#a030d8" },
    { effect = "wild", seconds = 10, color = "#a030d8" },
    { effect = "inverted", seconds = 8, color = "#a030d8" },
}

local floating = {}
local coming_back = 0 -- those that are gone and have to wait
local round = 0

local function distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(x * x + y * y + z * z)
end

local function wanted()
    return QUIET[match.current_phase()] and 0 or math.floor(match.setting("power_ups") or 0)
end

local function clear()
    for _, item in ipairs(floating) do
        if item.entity:exists() then item.entity:remove() end
    end
    floating = {}
end

local function is_free(place)
    for _, item in ipairs(floating) do
        if distance(item.place, place) < APART * 0.5 then return false end
    end
    for _, player in ipairs(game.players()) do
        if player:alive() and distance(player:position(), place) < FROM_STARTS then return false end
    end
    return true
end

local function add(count)
    for _, place in ipairs(game.places(count * 2, APART)) do
        if count > 0 and is_free(place) then
            local kind = KINDS[math.random(#KINDS)]
            local entity = game.spawn {
                position = { place.x, place.y + HEIGHT, place.z }, size = SIZE, model = "assets/props/power_" .. kind.effect .. ".glb",
                color = kind.color, lifetime = 3600, senses = 1,
            }
            if not entity then return end
            floating[#floating + 1] = { entity = entity, kind = kind, place = place }
            count = count - 1
        end
    end
end

local function fill()
    for i = #floating, 1, -1 do
        if not floating[i].entity:exists() then table.remove(floating, i) end
    end
    local missing = wanted() - #floating - coming_back
    if wanted() == 0 then
        if #floating > 0 then clear() end
    elseif missing > 0 then
        add(missing)
    end
end

-- Takes one away. Another one appears somewhere else after a while.
local function take(entity)
    for i, item in ipairs(floating) do
        if item.entity.id == entity.id then
            table.remove(floating, i)
            item.entity:remove()
            coming_back = coming_back + 1
            local current = round
            game.after(COMES_BACK, function()
                if round == current then coming_back = coming_back - 1 end
            end)
            return item
        end
    end
end

-- Bots know what helps and fetch it if it is on their way.
local function tell_bots()
    if #floating == 0 then return end
    for _, player in ipairs(game.players()) do
        if player:is_bot() and player:alive() and game.time() >= (player.data.next_power or 0) then
            local best, way = nil, BOT_WAY
            for _, item in ipairs(floating) do
                local far = distance(item.place, player:position())
                if item.kind.good and far < way and player:effect_left(item.kind.effect) < 2 then best, way = item, far end
            end
            if best then
                player:go_by(best.place)
                -- If it does not work out, the bot forgets about it for a while.
                player.data.next_power = game.time() + 10
            end
        end
    end
end

game.every(1, function()
    fill()
    tell_bots()
end)

game.on("PhaseChanged", function(event)
    if QUIET[event.phase] then
        clear()
        coming_back = 0
        round = round + 1
    end
end)

game.on("EntityTouched", function(event)
    local player = event.player
    if not player or not player:alive() then return end
    local item = take(event.entity)
    if not item then return end
    player:effect(item.kind.effect, item.kind.seconds)
    game.sound(item.kind.good and "assets/sounds/trap_gift.wav" or "assets/sounds/trap_snap.wav", item.place, 22)
end)

game.on("EntityAlarmed", function(event)
    if not event.hit then return end
    local item = take(event.entity)
    if not item then return end
    local middle = { x = item.place.x, y = item.place.y + HEIGHT, z = item.place.z }
    game.debris(middle, item.kind.color)
    game.sound("assets/sounds/break_glass.wav", middle, 35)
end)
