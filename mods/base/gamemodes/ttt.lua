-- TTT: a few traitors hide among the innocent. Only the traitors know each other.
-- Everything secret goes only to the player it is meant for. Nothing else ever leaves the server.

local setting = match.setting
local round, in_round = 0, false
local bodies = {}

local ROLE = game.action("role", "ttt.action.role", "T")
local SHOP = game.action("shop", "ttt.action.shop", "B")

local WEAPONS = {
    "base:pistol_revolver", "base:pistol_burst", "base:pistol_dual", "base:pistol_standard",
    "base:smg_cheap", "base:smg_compact", "base:smg_fast", "base:shotgun_sawed", "base:shotgun_pump",
    "base:rifle_budget", "base:rifle_allround", "base:rifle_burst", "base:rifle_heavy", "base:sniper_light", "base:mg_light",
}

-- Only what helps to hide, to flee and to fool others. Grenades that kill stay the advantage of the traitors, from their shop.
local GRENADES = { "base:grenade_smoke", "base:grenade_flash", "base:grenade_decoy" }

local function phase() return match.current_phase() end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function count(test)
    local number = 0
    each(function(player) if test(player) then number = number + 1 end end)
    return number
end

local function is_traitor(player) return player.data.role == "traitor" end

local function flat_distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(x * x + y * y + z * z)
end

-- ---------- What a player sees ----------

local function show_role(player, visible)
    local role = visible and player:alive() and player.data.role
    player:hud("role", role and "ttt.you." .. role or "")
    local mates = {}
    if role == "traitor" then
        each(function(other)
            if other ~= player and is_traitor(other) then table.insert(mates, other:name()) end
        end)
    end
    player:hud("mates", #mates > 0 and "ttt.mates|" .. table.concat(mates, ", ") or "")
    player:hud("points", role and role ~= "innocent" and "ttt.points|" .. player.data.points or "")
end

-- ---------- Shops ----------

local SHOPS = {
    traitor = {
        { name = "ttt.shop.vest", price = 1, give = function(player) player:set_armor(100) end },
        { name = "ttt.shop.grenade", price = 1, give = function(player) player:give("base:grenade_frag") end },
        { name = "ttt.shop.blade", price = 2, give = function(player) player:give_item("ttt:blade") end },
        { name = "ttt.shop.cleaner", price = 1, give = function(player) player:give_item("ttt:cleaner") end },
    },
    detective = {
        { name = "ttt.shop.vest", price = 1, give = function(player) player:set_armor(100) end },
        { name = "ttt.shop.medkit", price = 1, give = function(player) player:set_health(setting("max_health")) end },
        { name = "ttt.shop.tracks", price = 1, give = function(player) player:give_item("ttt:tracks") end },
    },
}

local function open_shop(player)
    local goods = player:alive() and in_round and SHOPS[player.data.role]
    if not goods then
        player:notice("ttt.no_shop")
        return
    end
    local lines = {}
    for i, item in ipairs(goods) do lines[i] = item.name end
    player:menu("ttt.shop.title|" .. player.data.points, lines, function(number)
        local item = goods[number]
        if not item or not player:alive() or not in_round then return end
        if player.data.points < item.price then
            player:notice("ttt.no_points")
            return
        end
        player.data.points = player.data.points - item.price
        item.give(player)
        player:notice("ttt.bought|" .. item.name)
    end)
end

-- ---------- Bodies ----------

local function leave_body(event)
    local victim, killer = event.victim, event.killer
    local position = victim:position()
    local ground = game.raycast({ x = position.x, y = position.y + 0.5, z = position.z }, { x = 0, y = -1, z = 0 }, 40)
    local look = victim:look()
    local entity = game.spawn {
        position = ground.position, size = { 0.6, 0.3, 0.6 }, color = "#3c4043", model = "assets/props/body.glb",
        rotation = { 0, math.deg(math.atan2(-look.x, -look.z)), 0 }, lifetime = 3600,
    }
    if not entity then return end
    table.insert(bodies, {
        entity = entity, name = victim:name(), role = victim.data.role, time = game.time(),
        weapon = event.weapon and game.weapon(event.weapon).name or "ttt.unknown", killer = killer and killer ~= victim and killer.id, found = false,
    })
end

local function nearest_body(player)
    local best, distance = nil, 2.2
    for _, body in ipairs(bodies) do
        if body.entity:exists() then
            local d = flat_distance(body.entity:position(), player:position())
            if d < distance then best, distance = body, d end
        end
    end
    return best
end

local function follow_tracks(player, body)
    local others = {}
    each(function(other)
        if other ~= player and other:alive() and other.id ~= body.killer then table.insert(others, other:name()) end
    end)
    local killer = body.killer and game.player(body.killer)
    if not killer or #others == 0 then
        player:message("ttt.no_tracks")
        return
    end
    local names = { killer:name(), others[math.random(#others)] }
    if math.random(2) == 1 then names[1], names[2] = names[2], names[1] end
    player:message("ttt.tracks|" .. names[1] .. "|" .. names[2])
end

local function examine(player)
    local body = nearest_body(player)
    if not body then return end
    if is_traitor(player) and player:has_item("ttt:cleaner") and not body.found then
        player:take_item("ttt:cleaner")
        body.entity:remove()
        player:notice("ttt.cleaned")
        return
    end

    local ago = math.floor(game.time() - body.time)
    player:message("ttt.body|" .. body.name .. "|ttt.role." .. body.role)
    player:message("ttt.body_details|" .. body.weapon .. "|" .. ago)
    if not body.found then
        body.found = true
        each(function(other) if other ~= player then other:message("ttt.found|" .. player:name() .. "|" .. body.name .. "|ttt.role." .. body.role) end end)
        if player.data.role == "detective" then player.data.points = player.data.points + 1 end
    end
    if player.data.role == "detective" and player:has_item("ttt:tracks") then
        player:take_item("ttt:tracks")
        follow_tracks(player, body)
    end
end

-- ---------- Rounds ----------

local function clear_round()
    in_round = false
    for _, body in ipairs(bodies) do
        if body.entity:exists() then body.entity:remove() end
    end
    bodies = {}
    game.clear_field()
end

local function scatter_weapons(number)
    for i, place in ipairs(game.places(number, 5)) do
        game.drop_weapon(WEAPONS[number > #WEAPONS and (i - 1) % #WEAPONS + 1 or math.random(#WEAPONS)], place)
    end
end

-- As many for each player as the host wants.
local function scatter_grenades(players)
    for i, place in ipairs(game.places(math.min(math.floor(players * setting("grenades")), 120), 4)) do
        game.drop_weapon(GRENADES[(i - 1) % #GRENADES + 1], place)
    end
end

local function prepare()
    clear_round()
    match.apply_settings()
    round = round + 1
    each(function(player)
        player.data.role = nil
        player.data.points = 0
        player:respawn()
        show_role(player, false)
    end)
    scatter_weapons(#game.players() * 3 + 8)
    scatter_grenades(#game.players())
    match.phase("prepare", setting("prepare_time"))
    game.banner("ttt.prepare|" .. round .. "|" .. math.floor(setting("rounds")), 5)
end

local function wait_for_players()
    if #game.players() >= setting("min_players") then
        prepare()
    elseif phase() ~= "waiting" then
        clear_round()
        match.phase("waiting", 0)
        each(function(player)
            player.data.role = nil
            player:respawn()
        end)
    end
end

local function start()
    local players = {}
    each(function(player) if player:alive() then table.insert(players, player) end end)
    if #players < setting("min_players") then return wait_for_players() end
    for i = #players, 2, -1 do
        local other = math.random(i)
        players[i], players[other] = players[other], players[i]
    end

    local traitors = math.max(1, math.floor(#players / setting("players_per_traitor")))
    local detectives = #players >= setting("detective_from") and 1 or 0
    for i, player in ipairs(players) do
        player.data.role = i <= traitors and "traitor" or i <= traitors + detectives and "detective" or "innocent"
        player.data.points = player.data.role == "innocent" and 0 or 2
    end
    in_round = true
    match.phase("live", setting("round_minutes") * 60)
    each(function(player)
        if not player.data.role then return end
        player:notice("ttt.start")
        player:sound("assets/sounds/radio.wav")
        if player.data.role == "detective" then
            -- Everybody may know who the detective is.
            each(function(other) other:message("ttt.detective_is|" .. player:name()) end)
        end
    end)
end

local function end_round(winner)
    if not in_round then return end
    in_round = false
    local names = {}
    each(function(player)
        local role = player.data.role
        if role then
            if role == "traitor" then table.insert(names, player:name()) end
            if (role == "traitor") == (winner == "traitor") then player.data.score = (player.data.score or 0) + (role == "traitor" and 2 or 1) end
        end
    end)
    game.banner("ttt.win." .. winner, setting("end_time"))
    each(function(player) player:message("ttt.traitors_were|" .. table.concat(names, ", ")) end)
    match.phase("round_end", setting("end_time"))
    -- Everybody knows the traitors now, so the last kill is no secret any more.
    match.show_last_kill()
end

local function check_end()
    if not in_round then return end
    local bad = count(function(player) return player:alive() and is_traitor(player) end)
    local good = count(function(player) return player:alive() and player.data.role and not is_traitor(player) end)
    if bad == 0 then end_round("innocent") elseif good == 0 then end_round("traitor") end
end

local function finish_match()
    local winner, best = 0, 0
    each(function(player)
        local score = player.data.score or 0
        player:add_kills(score - player:kills())
        if score > best then winner, best = player.id, score elseif score == best then winner = 0 end
    end)
    match.finish(winner)
end

game.on("MatchStart", function()
    round = 0
    bodies = {}
    in_round = false
    each(function(player) player.data = {} end)
    match.phase("waiting", 0)
    game.after(1, function() if phase() == "waiting" then wait_for_players() end end)
end)

game.on("PlayerJoin", function(event)
    if phase() == "waiting" or phase() == "prepare" then event.player:respawn() end
    if phase() == "waiting" then wait_for_players() elseif phase() == "prepare" then
        scatter_weapons(3)
        scatter_grenades(1)
    end
end)

game.on("PlayerLeave", function(event)
    -- Still in the list while this runs.
    event.player.data.role = nil
    check_end()
end)

game.on("PlayerDamage", function(event)
    if not in_round then
        event.cancel = true
        return
    end
    local attacker = event.attacker
    if attacker and event.weapon == "base:knife" and is_traitor(attacker) and attacker:has_item("ttt:blade") then
        attacker:take_item("ttt:blade")
        event.damage = 1000
    end
end)

game.on("PlayerDeath", function(event)
    if not in_round or not event.victim.data.role then return end
    leave_body(event)
    local killer = event.killer
    if killer and killer ~= event.victim and is_traitor(killer) and not is_traitor(event.victim) then
        killer.data.points = killer.data.points + 1
    end
    show_role(event.victim, false)
    event.victim:message("ttt.dead")
    check_end()
end)

game.on("UsePressed", function(event) examine(event.player) end)

game.on("ActionPressed", function(event)
    if event.action == ROLE then show_role(event.player, true) elseif event.action == SHOP then open_shop(event.player) end
end)

game.on("ActionReleased", function(event)
    if event.action == ROLE then show_role(event.player, false) end
end)

game.on("PhaseEnded", function(event)
    if event.phase == "prepare" then
        start()
    elseif event.phase == "live" then
        end_round("innocent")
    elseif event.phase == "round_end" then
        if round >= setting("rounds") then finish_match() else wait_for_players() end
    elseif event.phase == "result" then
        match.restart()
    end
end)
