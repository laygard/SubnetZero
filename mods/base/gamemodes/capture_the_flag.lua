-- Capture the Flag: take the flag of the others and carry it to your own.
--
-- Works on every map. The zones "flag_a" (blue) and "flag_b" (red) say where the flags stand, their middle counts.
-- Without them the game looks for an open place on each side of the map.

local STEP = 0.1
local FLAG = "assets/props/flag.glb"
local STAND = "assets/props/flag_stand.glb"
local HEIGHT = 2.2          -- of the flag, its origin is in the middle
local REACH = 1.4           -- meters to a flag that somebody takes
local HOME = 1.8            -- radius of the place where a flag has to be brought
local BELOW, ABOVE = 1.5, 2.2
local IMPATIENT = 150       -- seconds without a point until bots risk more
local FALLBACK_RETURN = 60  -- if nobody could bring a flag back otherwise

local COLORS = { "team_1", "team_2" }

local setting = match.setting
local flags = {}  -- for each team: home, state ("home", "carried", "dropped"), place, carrier (id), back_at, entity, stand

local last_point = 0

local function other(team) return 3 - team end
local function running() return match.current_phase() == "running" end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function flat_distance(a, b)
    local x, z = a.x - b.x, a.z - b.z
    return math.sqrt(x * x + z * z)
end

local function near(player, place, reach)
    local position = player:position()
    local height = position.y - place.y
    return flat_distance(position, place) <= reach and height > -BELOW and height < ABOVE
end

local function above(place, height) return { x = place.x, y = place.y + height, z = place.z } end

local function ground_below(place)
    local hit = game.raycast(above(place, 0.5), { 0, -1, 0 }, 30)
    return hit.hit and hit.position or nil
end

-- ---------- Display ----------

local function show(team)
    local flag = flags[team]
    -- Without markers everybody has to look for a flag that is gone, but the bases stay known.
    local seen = setting("flag_markers") > 0
    if flag.state == "home" then
        game.marker("base_" .. team, { position = flag.home, radius = HOME, color = COLORS[team], label = "ctf.flag_" .. team })
        game.marker("flag_" .. team, nil)
        return
    end
    game.marker("base_" .. team, {
        position = flag.home, radius = HOME, color = COLORS[team], label = "ctf.base_" .. team, status = "ctf." .. flag.state .. "_" .. team,
    })
    game.marker("flag_" .. team, seen and {
        position = flag.place, color = COLORS[team], label = "ctf.flag_" .. team, player = flag.carrier and game.player(flag.carrier),
    } or nil)
end

-- What has a model is there only once: at its place or on somebody's back.
local function place_models(team)
    local flag = flags[team]
    if not flag.stand or not flag.stand:exists() then
        flag.stand = game.spawn { position = above(flag.home, 0.06), size = { 1.1, 0.1, 1.1 }, model = STAND, color = COLORS[team], lifetime = 3600 }
    end
    if flag.state == "carried" then
        if flag.entity and flag.entity:exists() then flag.entity:remove() end
        flag.entity = nil
    elseif not flag.entity or not flag.entity:exists() then
        local lift = flag.state == "home" and 0.08 or 0
        flag.entity = game.spawn { position = above(flag.place, HEIGHT / 2 + lift), size = { 0.3, HEIGHT, 0.3 }, model = FLAG, color = COLORS[team], lifetime = 3600 }
    end
end

local function change(team, state, place, carrier)
    local flag = flags[team]
    if flag.entity and flag.entity:exists() then flag.entity:remove() end
    flag.entity = nil
    flag.state, flag.place, flag.carrier = state, place, carrier
    flag.back_at = nil
    place_models(team)
    show(team)
end

local function sound_for(team, good, bad)
    each(function(player) player:sound(player:team() == team and good or bad, 0.8) end)
end

-- ---------- Rules ----------

local function release(flag)
    local carrier = flag.carrier and game.player(flag.carrier)
    if carrier then
        carrier:carry(nil)
        carrier:set_movement { speed = 1 }
        carrier:hud("flag", "")
    end
end

local function send_home(team, tell)
    release(flags[team])
    change(team, "home", flags[team].home)
    if tell then
        game.banner("ctf.returned_" .. team, 2.5)
        sound_for(team, "assets/sounds/level_up.wav", "assets/sounds/level_down.wav")
    end
end

local function take(player, team)
    change(team, "carried", player:position(), player.id)
    player:carry(FLAG, COLORS[team])
    player:set_movement { speed = setting("flag_speed") / 100 }
    player:hud("flag", "ctf.you_carry")
    game.banner("ctf.taken_" .. team .. "|" .. player:name(), 2.5)
    sound_for(other(team), "assets/sounds/level_up.wav", "assets/sounds/radio.wav")
end

local function drop(team)
    local flag = flags[team]
    release(flag)
    local place = ground_below(flag.place)
    -- Fallen out of the map: nobody could ever reach it.
    if not place then return send_home(team, true) end
    change(team, "dropped", place)
    local wait = setting("flag_return")
    if wait == 0 and setting("flag_touch") == 0 then wait = FALLBACK_RETURN end
    if wait > 0 then flag.back_at = game.time() + wait end
    game.banner("ctf.lost_" .. team, 2)
end

local function finish()
    local first, second = match.team_score(1), match.team_score(2)
    match.finish(first == second and 0 or first > second and 1 or 2)
end

local function capture(player, team)
    send_home(team)
    local winner = other(team)
    match.add_team_score(winner, 1)
    last_point = game.time()
    game.banner("ctf.captured_" .. winner .. "|" .. player:name(), 3)
    game.sound(winner == 1 and "assets/sounds/round_defend.wav" or "assets/sounds/round_attack.wav", flags[winner].home, 300)
    if match.team_score(winner) >= setting("flag_points") then finish() end
end

local function update(team)
    local flag = flags[team]
    if flag.state == "carried" then
        local carrier = game.player(flag.carrier)
        if not carrier or not carrier:alive() or carrier:team() == team then return drop(team) end
        flag.place = carrier:position()
        local own = flags[other(team)]
        if near(carrier, own.home, HOME) then
            if own.state == "home" or setting("flag_home") == 0 then
                capture(carrier, team)
            elseif game.time() >= (carrier.data.told or 0) then
                carrier.data.told = game.time() + 4
                carrier:notice("ctf.wait")
            end
        end
        return
    end

    if flag.back_at and game.time() >= flag.back_at then return send_home(team, true) end
    for _, player in ipairs(game.players()) do
        if player:alive() and near(player, flag.place, REACH) then
            if player:team() == other(team) then return take(player, team) end
            if player:team() == team and flag.state == "dropped" and setting("flag_touch") > 0 then return send_home(team, true) end
        end
    end
end

-- ---------- Bots ----------

-- A place of its own for every bot, the same one until its job changes.
local function around(bot, place, job, spread)
    local data = bot.data
    if data.job ~= job or not data.post or flat_distance(data.post_from, place) > 0.5 then
        local angle, way = math.random() * 2 * math.pi, math.random() * spread
        data.job, data.post_from = job, place
        data.post = { x = place.x + math.cos(angle) * way, y = place.y, z = place.z + math.sin(angle) * way }
    end
    return data.post
end

-- Somebody who runs is only looked for again when the old place is far off, otherwise the bots would plan all the time.
local function chase(bot, flag, radius)
    local data = bot.data
    if data.job ~= "chase" or not data.post or flat_distance(data.post, flag.place) > 5 then
        data.job, data.post, data.post_from = "chase", flag.place, flag.place
    end
    bot:go_to(data.post, { radius = radius })
end

local function direct_bots()
    local number = { 0, 0 }
    -- When nothing happens for a long time, nobody stays at home and most of them run.
    local risk = game.time() - last_point > IMPATIENT
    each(function(player)
        local team = player:team()
        if not player:is_bot() or not player:alive() or not number[team] then return end
        number[team] = number[team] + 1
        local own, theirs = flags[team], flags[other(team)]
        local defends = number[team] % 5 == 2 and not risk
        if theirs.carrier == player.id then
            player:go_to(own.home, { radius = 0.7, run = own.state == "home", hold = true })
        elseif own.state == "dropped" and (defends or flat_distance(player:position(), own.place) < 20) then
            player:go_to(own.place, { radius = 0.5, hold = true })
        elseif own.state == "carried" and (defends or theirs.state == "carried") then
            chase(player, own, 1)
        elseif defends then
            player:go_to(around(player, own.home, "defend", 7), { radius = 2, hold = true })
        elseif theirs.state == "carried" then
            -- Somebody has to keep the way back free.
            chase(player, theirs, 4)
        else
            -- One runs for it while the others keep the opponents busy.
            player:go_to(theirs.place, { radius = 0.5, hold = true, run = number[team] % 5 == 3 or (risk and number[team] % 5 ~= 1) })
        end
    end)
end

-- ---------- Match ----------

local function find_homes()
    local homes = {}
    for team, name in ipairs { "flag_a", "flag_b" } do
        local zone = game.zone(name)
        homes[team] = zone and (ground_below(zone.position) or zone.position)
    end
    if homes[1] and homes[2] then return homes end
    return game.bases(HOME + 1)
end

local function settle(player)
    local flag = flags[player:team()]
    if flag then player:set_spawn_near(flag.home) end
    player.data.settled = player:team()
end

game.on("MatchStart", function()
    match.goal(setting("flag_points"))
    local homes = find_homes()
    for team = 1, 2 do
        flags[team] = { home = homes[team], place = homes[team], state = "home" }
        place_models(team)
        show(team)
    end
    each(settle)
    last_point = game.time()
    match.phase("running", setting("flag_minutes") * 60)
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then finish() elseif event.phase == "result" then match.restart() end
end)

game.on("PlayerJoin", function(event) settle(event.player) end)

game.on("PlayerSpawn", function(event)
    local player = event.player
    for team = 1, 2 do
        -- After a change of the team there was no death.
        if flags[team].carrier == player.id then drop(team) end
    end
    if player.data.settled ~= player:team() then
        settle(player)
        player:relocate()
    end
end)

game.on("PlayerDeath", function(event)
    for team = 1, 2 do
        if flags[team].carrier == event.victim.id then drop(team) end
    end
end)

game.on("PlayerLeave", function(event)
    for team = 1, 2 do
        if flags[team].carrier == event.player.id then drop(team) end
    end
end)

game.every(STEP, function()
    for team = 1, 2 do
        if running() and flags[team] then update(team) end
    end
end)

game.every(0.5, function()
    if not running() then return end
    direct_bots()
    for team = 1, 2 do place_models(team) end
end)
