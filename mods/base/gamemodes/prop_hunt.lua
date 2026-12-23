-- Prop Hunt: one team turns into objects and hides between real ones, the other one searches.
-- After every round the sides change.

local setting = match.setting
local round = 0
local props = {}
local STEP = 0.25

-- Size as wide, high, deep in meters. Small objects are hard to hit but do not survive much.
local KINDS = {
    { model = "crate", size = { 0.9, 0.9, 0.9 } },
    { model = "crate_small", size = { 0.5, 0.45, 0.5 } },
    { model = "barrel", size = { 0.6, 0.9, 0.6 } },
    { model = "canister", size = { 0.36, 0.48, 0.2 } },
    { model = "cone", size = { 0.4, 0.62, 0.4 } },
    { model = "bucket", size = { 0.32, 0.32, 0.32 } },
    { model = "toolbox", size = { 0.5, 0.26, 0.24 } },
    { model = "gas_bottle", size = { 0.32, 0.72, 0.32 } },
    { model = "tires", size = { 0.68, 0.66, 0.68 } },
    { model = "chair", size = { 0.46, 0.86, 0.5 } },
    { model = "plant", size = { 0.5, 1.05, 0.5 } },
    { model = "cable_drum", size = { 0.48, 0.8, 0.8 } },
}

local TAUNTS = { "assets/sounds/taunt_whistle.wav", "assets/sounds/taunt_honk.wav", "assets/sounds/taunt_knock.wav" }
local TAUNT = game.action("taunt", "hunt.action.taunt", "T")

local function phase() return match.current_phase() end

local function hiding_team() return round % 2 == 1 and 1 or 2 end

local function hides(player) return player:team() == hiding_team() end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function count(test)
    local number = 0
    each(function(player) if test(player) then number = number + 1 end end)
    return number
end

local function model_of(kind) return "assets/props/" .. kind.model .. ".glb" end

local function health_of(kind)
    local volume = kind.size[1] * kind.size[2] * kind.size[3]
    return math.floor(math.max(25, math.min(150, 30 + volume * 180)))
end

-- ---------- Objects of the map ----------

local function scatter_props()
    props = {}
    local spots = game.places(math.floor(setting("props")), 2)
    for i, place in ipairs(spots) do
        local kind = KINDS[(i - 1) % #KINDS + 1]
        local turn = math.random(360)
        local entity = game.spawn { position = place, size = kind.size, color = "#8a6d45", model = model_of(kind), rotation = { 0, turn, 0 }, lifetime = 3600 }
        if entity then table.insert(props, { entity = entity, kind = kind, position = place }) end
    end
end

local function clear_props()
    for _, prop in ipairs(props) do
        if prop.entity:exists() then prop.entity:remove() end
    end
    props = {}
end

-- Distance along a ray to an upright box, or nil.
local function hit_box(origin, direction, position, size, extra)
    local wide = math.max(size[1], size[3]) / 2 + extra
    local low = { position.x - wide, position.y - extra, position.z - wide }
    local high = { position.x + wide, position.y + size[2] + extra, position.z + wide }
    local from, to = { origin.x, origin.y, origin.z }, { direction.x, direction.y, direction.z }
    local near, far = 0, math.huge
    for axis = 1, 3 do
        if math.abs(to[axis]) < 1e-6 then
            if from[axis] < low[axis] or from[axis] > high[axis] then return nil end
        else
            local a, b = (low[axis] - from[axis]) / to[axis], (high[axis] - from[axis]) / to[axis]
            if a > b then a, b = b, a end
            near, far = math.max(near, a), math.min(far, b)
            if near > far then return nil end
        end
    end
    return near
end

local function prop_in_view(player, reach, extra)
    local eye, look = player:eye(), player:look()
    local wall = game.raycast(eye, look, reach, player)
    local best, distance = nil, wall.distance + 0.05
    if wall.player then return nil end
    for _, prop in ipairs(props) do
        local hit = hit_box(eye, look, prop.position, prop.kind.size, extra)
        if hit and hit < distance then best, distance = prop, hit end
    end
    return best
end

-- ---------- Players ----------

local function become(player, kind, fresh)
    -- The share of the health stays, so changing does not heal.
    local before = player.data.kind
    local share = not fresh and before and player:health() / health_of(before) or 1
    player.data.kind = kind
    player:disguise { model = model_of(kind), size = kind.size }
    player:set_health(math.max(1, math.floor(health_of(kind) * share + 0.5)))
    player:hud("prop", "hunt.you_are|prop." .. kind.model .. "|" .. player:health())
end

local function equip(player)
    player:reset_inventory()
    if hides(player) then
        become(player, KINDS[math.random(#KINDS)], true)
        player:hud("help", "hunt.help_hide")
        player:hud("help_sound", "hunt.help_sound")
    else
        player:give("base:smg_compact")
        player:give("base:pistol_revolver")
        player:hud("prop", "")
        player:hud("help_sound", "")
        player:hud("help", "hunt.help_seek|" .. math.floor(setting("wrong_shot")))
    end
end

local function show_left()
    local left = count(function(player) return hides(player) and player:alive() end)
    each(function(player) player:hud("left", "hunt.left|" .. left) end)
end

-- ---------- Rounds ----------

local function begin_round()
    clear_props()
    game.clear_field()
    match.apply_settings()
    round = round + 1
    scatter_props()
    match.phase("hide", setting("hide_time"))
    each(function(player)
        player.data.kind = nil
        player:respawn()
        equip(player)
        if hides(player) then
            player:notice("hunt.hide_now|" .. math.floor(setting("hide_time")))
        else
            player:set_frozen(true)
            player:cover("#000000", setting("hide_time"))
            player:notice("hunt.wait")
        end
    end)
    game.banner("hunt.round|" .. round .. "|" .. math.floor(setting("rounds")), 4)
    show_left()
end

local function wait_for_players()
    if count(function(player) return player:team() == 1 end) > 0 and count(function(player) return player:team() == 2 end) > 0 then
        begin_round()
    elseif phase() ~= "waiting" then
        clear_props()
        match.phase("waiting", 0)
        each(function(player)
            player:respawn()
            for _, line in ipairs { "prop", "help", "help_sound", "left" } do player:hud(line, "") end
        end)
    end
end

local function end_round(winner)
    if phase() ~= "hide" and phase() ~= "live" then return end
    match.add_team_score(winner, 1)
    game.banner(winner == hiding_team() and "hunt.hiders_win" or "hunt.seekers_win", setting("end_time"))
    each(function(player) player:cover("#000000", 0) end)
    match.phase("round_end", setting("end_time"))
end

local function check_end()
    if phase() ~= "hide" and phase() ~= "live" then return end
    if count(function(player) return hides(player) and player:alive() end) == 0 then
        end_round(3 - hiding_team())
    elseif count(function(player) return not hides(player) and player:alive() end) == 0 then
        end_round(hiding_team())
    end
end

local function taunt(player)
    player.data.next_taunt = game.time() + setting("taunt_time")
    game.sound(TAUNTS[math.random(#TAUNTS)], player:position(), 35)
end

game.on("MatchStart", function()
    round = 0
    props = {}
    match.goal(0)
    match.phase("waiting", 0)
    game.after(1, function() if phase() == "waiting" then wait_for_players() end end)
end)

game.on("PlayerJoin", function(event)
    if phase() == "waiting" then
        event.player:respawn()
        wait_for_players()
    end
end)

game.on("PlayerLeave", function(event)
    local leaving = event.player
    if phase() ~= "hide" and phase() ~= "live" then return end
    if count(function(player) return player ~= leaving and hides(player) and player:alive() end) == 0 then
        end_round(3 - hiding_team())
    elseif count(function(player) return player ~= leaving and not hides(player) and player:alive() end) == 0 then
        end_round(hiding_team())
    end
end)

game.on("PlayerDamage", function(event)
    local attacker = event.attacker
    if phase() ~= "live" or (attacker and attacker ~= event.victim and hides(attacker)) then event.cancel = true end
end)

game.on("PlayerDeath", function(event)
    if phase() ~= "hide" and phase() ~= "live" then return end
    local killer = event.killer
    if killer and killer ~= event.victim and not hides(killer) and killer:alive() then
        killer:set_health(match.setting("max_health"))
        killer:refill()
    end
    show_left()
    check_end()
end)

-- A bullet into a real object costs the seeker health.
game.on("WeaponFired", function(event)
    local player = event.player
    if phase() ~= "live" or hides(player) or not player:alive() then return end
    local weapon = game.weapon(event.weapon)
    if prop_in_view(player, weapon and weapon.class == "melee" and 2 or 80, 0) then
        player:hurt(math.floor(setting("wrong_shot")))
    end
end)

game.on("UsePressed", function(event)
    local player = event.player
    if not hides(player) or not player:alive() or (phase() ~= "hide" and phase() ~= "live") then return end
    local prop = prop_in_view(player, 6, 0.15)
    if prop then become(player, prop.kind, false) else player:notice("hunt.nothing") end
end)

game.on("ActionPressed", function(event)
    local player = event.player
    if event.action == TAUNT and phase() == "live" and hides(player) and player:alive() and (player.data.pause or 0) < game.time() then
        player.data.pause = game.time() + 2
        taunt(player)
    end
end)

game.every(STEP, function()
    if phase() ~= "live" then return end
    each(function(player)
        if not hides(player) or not player:alive() then return end
        if game.time() >= (player.data.next_taunt or 0) then taunt(player) end
        local kind = player.data.kind
        if kind then player:hud("prop", "hunt.you_are|prop." .. kind.model .. "|" .. player:health()) end
    end)
end)

game.on("PhaseEnded", function(event)
    if event.phase == "hide" then
        match.phase("live", setting("search_time"))
        each(function(player)
            if hides(player) then
                -- Not all at the same moment.
                player.data.next_taunt = game.time() + setting("taunt_time") * (0.6 + math.random() * 0.5)
            else
                player:set_frozen(false)
                player:cover("#000000", 0)
                player:notice("hunt.search")
            end
        end)
    elseif event.phase == "live" then
        end_round(hiding_team())
    elseif event.phase == "round_end" then
        if round >= setting("rounds") then
            local blue, red = match.team_score(1), match.team_score(2)
            match.finish(blue > red and 1 or red > blue and 2 or 0)
        else
            wait_for_players()
        end
    elseif event.phase == "result" then
        match.restart()
    end
end)
