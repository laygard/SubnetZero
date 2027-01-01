-- Surprises that lie around on the map in every mode. The host sets how many with the rule "traps", 0 means none.
-- Everybody can see them. One that was used comes back somewhere else after a while.
local COMES_BACK = 12   -- seconds
local FROM_STARTS = 4   -- meters between a trap and somebody who has just started
local APART = 7         -- meters between two traps
local ARROW_SECONDS = 10 -- so long everybody sees where the alarm has gone off
local QUIET = { result = true, round_end = true, waiting = true }

local traps = {}
local coming_back = 0 -- used ones that have to wait
local round = 0
local alarmed = {}    -- by player id: until when

local function distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(x * x + y * y + z * z)
end

local function wanted()
    return QUIET[match.current_phase()] and 0 or math.floor(match.setting("traps") or 0)
end

-- ---------- What they do ----------

local function mine(player, place)
    game.sound("assets/sounds/trap_click.wav", place, 25)
    game.after(0.45, function() game.explode { position = place, radius = 4.5, damage = 90 } end)
end

local function spring(player, place)
    game.sound("assets/sounds/trap_spring.wav", place, 30)
    local speed = player:velocity()
    player:set_velocity { x = speed.x * 1.3, y = 7.7, z = speed.z * 1.3 }
end

local function mousetrap(player, place)
    game.sound("assets/sounds/trap_snap.wav", place, 30)
    player:hurt(20)
    if not player:alive() then return end
    local phase = match.current_phase()
    player:set_frozen(true)
    player:notice("traps.caught")
    game.after(1.6, function()
        -- In another phase the mode decides who may move.
        if match.current_phase() == phase then player:set_frozen(false) end
    end)
end

local function flash(player, place)
    game.sound("assets/sounds/flash.wav", place, 45)
    player:cover("#ffffff", 1.6)
end

-- A huge arrow points at whoever has set off the alarm, for everybody and through walls.
local function point_at(player)
    alarmed[player.id] = game.time() + ARROW_SECONDS
    game.marker("alarm_" .. player.id, { player = player, color = "#ff2a1a", label = "traps.alarm_here", arrow = true })
end

game.every(0.2, function()
    for id, ends in pairs(alarmed) do
        local player = game.player(id)
        if not (player and player:alive()) or game.time() >= ends then
            alarmed[id] = nil
            game.marker("alarm_" .. id, nil)
        end
    end
end)

local function alarm(player, place)
    player:notice("traps.alarm")
    point_at(player)
    for i = 0, 2 do
        game.after(i * 1.1, function() game.sound("assets/sounds/trap_alarm.wav", place, 80) end)
    end
end

local function present(player, place)
    if math.random() < 0.7 then
        game.sound("assets/sounds/trap_gift.wav", place, 20)
        player:set_health(math.min(player:health() + 40, math.max(player:health(), math.floor(match.setting("max_health")))))
        player:refill()
        player:notice("traps.gift")
    else
        game.sound("assets/sounds/trap_click.wav", place, 25)
        player:notice("traps.bad_gift")
        game.after(0.7, function() game.explode { position = place, radius = 3.5, damage = 60 } end)
    end
end

local KINDS = {
    { act = mine, model = "assets/props/trap_mine.glb", size = { 0.5, 0.12, 0.5 }, color = "#50563c" },
    { act = spring, model = "assets/props/trap_spring.glb", size = { 0.8, 0.22, 0.8 }, color = "#3c78c8" },
    { act = mousetrap, model = "assets/props/trap_mouse.glb", size = { 0.5, 0.14, 0.9 }, color = "#c89a64" },
    { act = flash, model = "assets/props/trap_flash.glb", size = { 0.36, 0.3, 0.36 }, color = "#e8e8e8" },
    { act = alarm, model = "assets/props/trap_alarm.glb", size = { 0.4, 0.42, 0.4 }, color = "#d03020" },
    { act = present, model = "assets/props/trap_gift.glb", size = { 0.5, 0.5, 0.5 }, color = "#c03040" },
}

-- ---------- Where they are ----------

local function clear()
    for _, trap in ipairs(traps) do
        if trap.entity:exists() then trap.entity:remove() end
    end
    traps = {}
end

local function is_free(place)
    for _, trap in ipairs(traps) do
        if distance(trap.place, place) < APART * 0.5 then return false end
    end
    for _, player in ipairs(game.players()) do
        if player:alive() and distance(player:position(), place) < FROM_STARTS + 2 then return false end
    end
    return true
end

local function lay(count)
    for _, place in ipairs(game.places(count * 2, APART)) do
        if count > 0 and is_free(place) then
            local kind = KINDS[math.random(#KINDS)]
            local entity = game.spawn {
                position = { place.x, place.y + kind.size[2] / 2 + 0.005, place.z }, size = kind.size, model = kind.model, color = kind.color,
                rotation = { 0, math.random(0, 359), 0 }, lifetime = 3600,
            }
            if not entity then return end
            traps[#traps + 1] = { entity = entity, kind = kind, place = place }
            count = count - 1
        end
    end
end

local function fill()
    for i = #traps, 1, -1 do
        if not traps[i].entity:exists() then table.remove(traps, i) end
    end
    local missing = wanted() - #traps - coming_back
    if wanted() == 0 then
        if #traps > 0 then clear() end
    elseif missing > 0 then
        lay(missing)
    end
end

game.every(1, fill)

game.on("PhaseChanged", function(event)
    if QUIET[event.phase] then
        clear()
        for id in pairs(alarmed) do game.marker("alarm_" .. id, nil) end
        alarmed = {}
        coming_back = 0
        round = round + 1
    end
end)

-- Nobody starts right next to one.
game.on("PlayerSpawn", function(event)
    local start = event.player:position()
    -- A new life begins without the arrow of the last one.
    if alarmed[event.player.id] then
        alarmed[event.player.id] = nil
        game.marker("alarm_" .. event.player.id, nil)
    end
    for i = #traps, 1, -1 do
        if distance(traps[i].place, start) < FROM_STARTS then
            traps[i].entity:remove()
            table.remove(traps, i)
        end
    end
end)

game.on("EntityTouched", function(event)
    local player = event.player
    if not event.entity or not player or not player:alive() then return end
    for i, trap in ipairs(traps) do
        if trap.entity.id == event.entity.id then
            table.remove(traps, i)
            trap.entity:remove()
            coming_back = coming_back + 1
            local current = round
            game.after(COMES_BACK, function()
                if round == current then coming_back = coming_back - 1 end
            end)
            trap.kind.act(player, trap.place)
            return
        end
    end
end)
