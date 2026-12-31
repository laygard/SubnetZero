-- Infection: a few zombies hunt everybody else, and whoever they get joins them.
--
-- The last survivor wins the round. When the time is over, everybody who is still alive has won it.
-- After all rounds the player with the most of them wins, and with equally many the one with more kills.

local STEP = 0.25
local BOT_STEP = 0.7
local CLAWS = "base:zombie_claws"
local FIGURE = "base:zombie"
local SURVIVORS, ZOMBIES = 1, 2
local FEW = 2             -- against so few survivors the first zombie is not stronger than the others

local FLEE = 7            -- meters at which a surviving bot runs away
local POSTS, APART = 24, 8 -- places on the map for surviving bots
local DRY_TIME = 30       -- seconds such a place should stay above rising water

local function files(name, number)
    local list = {}
    for i = 1, number do list[i] = "assets/sounds/zombie/" .. name .. "_" .. i .. ".ogg" end
    return list
end

local GROANS, TURNS = files("groan", 6), files("turn", 3)
local GROAN_REACH = 28

local setting = match.setting
local round = 0
local began_with = 0   -- survivors right after the outbreak
local last = nil       -- id of the last survivor
local next_ammo = 0
local posts = {}

local function phase() return match.current_phase() end
local function live() return phase() == "live" end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function is_zombie(player) return player.data.zombie == true end

-- Without somebody who is just leaving.
local function select(test, leaving)
    local found = {}
    each(function(player)
        if player ~= leaving and test(player) then found[#found + 1] = player end
    end)
    return found
end

local function survivors(leaving)
    return select(function(player) return not is_zombie(player) and player:alive() end, leaving)
end

local function zombies(leaving) return select(is_zombie, leaving) end

local function distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    -- Another floor is farther away than it looks.
    return math.sqrt(x * x + z * z + 4 * y * y)
end

local function pick(list) return list[math.random(#list)] end

-- ---------- Display ----------

local function set_score(team, number) match.add_team_score(team, number - match.team_score(team)) end

local function show(leaving)
    local left, infected = #survivors(leaving), #zombies(leaving)
    set_score(SURVIVORS, left)
    set_score(ZOMBIES, infected)
    each(function(player)
        local role = ""
        if live() then role = is_zombie(player) and "infection.you_zombie" or "infection.you_survivor" end
        player:hud("role", role)
        player:hud("left", live() and "infection.left|" .. left or "")
        player:hud("wins", "infection.wins|" .. (player.data.wins or 0))
    end)
end

-- ---------- Roles ----------

-- Can be called as often as somebody likes.
local function make_zombie(player)
    local data = player.data
    data.zombie = true
    if player:team() ~= ZOMBIES then player:set_team(ZOMBIES) end
    player:set_loadout { CLAWS }
    player:set_figure(FIGURE)
    if not player:alive() then return end
    player:reset_inventory()
    player:set_armor(0)
    player:set_helmet(false)
    player:set_health(setting(data.first and began_with > FEW and "first_zombie_health" or "zombie_health"))
    player:set_movement { speed = setting("zombie_speed") / 100 }
end

local function make_survivor(player)
    local data = player.data
    data.zombie, data.first, data.rise, data.won = false, false, nil, false
    data.post = nil
    if player:team() ~= SURVIVORS then player:set_team(SURVIVORS) end
    player:set_loadout(nil)
    player:set_figure(nil)
end

-- Everybody has a turn: those who have begun as a zombie least often come first.
local function draw_first(number)
    local candidates = survivors()
    for i = #candidates, 2, -1 do
        local other = math.random(i)
        candidates[i], candidates[other] = candidates[other], candidates[i]
    end
    table.sort(candidates, function(a, b)
        local first, second = a.data.firsts or 0, b.data.firsts or 0
        if first ~= second then return first < second end
        return a.data.order < b.data.order
    end)
    local chosen = {}
    for i = 1, number do
        local player = candidates[i]
        player.data.firsts = (player.data.firsts or 0) + 1
        player.data.first, player.data.zombie = true, true
        player:set_team(ZOMBIES)
        chosen[i] = player
    end
    -- Only now all of them are known, so none starts next to a survivor.
    for _, player in ipairs(chosen) do
        player:relocate()
        make_zombie(player)
        player:notice("infection.first")
        game.sound(pick(TURNS), player:position(), 60)
    end
end

-- ---------- Rounds ----------

local function win_round(player)
    if player.data.won then return end
    player.data.won = true
    player.data.wins = (player.data.wins or 0) + 1
end

local function forget_last()
    last = nil
    game.marker("last", nil)
end

local function begin_round()
    game.clear_field()
    match.apply_settings()
    round = round + 1
    forget_last()
    match.phase("outbreak", setting("infection_prepare"))
    each(make_survivor)
    each(function(player) player:respawn() end)
    game.banner("infection.round|" .. round .. "|" .. math.floor(setting("rounds")), 4)
    show()
end

local function wait_for_players(leaving)
    if #select(function() return true end, leaving) >= 2 then
        begin_round()
    elseif phase() ~= "waiting" then
        forget_last()
        match.phase("waiting", 0)
        each(function(player)
            if player == leaving then return end
            make_survivor(player)
            player:respawn()
        end)
        show(leaving)
    end
end

local function outbreak()
    match.phase("live", setting("infection_time"))
    each(function(player)
        player.data.order = math.random()
        -- Still loading. Nobody may appear as a survivor when half of the round is over.
        if not player:alive() then player.data.zombie = true end
    end)
    local players = #survivors()
    local number = math.min(players - 1, math.max(1, math.floor(players / setting("infection_per_zombie") + 0.5)))
    began_with = players - number
    draw_first(number)
    next_ammo = game.time() + setting("infection_ammo")
    posts = game.places(POSTS, APART)
    game.banner("infection.outbreak", 3)
    each(function(player)
        if not is_zombie(player) then player:notice("infection.run") end
    end)
    show()
end

local function end_round(text)
    game.marker("last", nil)
    game.banner(text, setting("end_time"))
    match.phase("round_end", setting("end_time"))
    show()
end

local function check(leaving)
    if not live() then return end
    local left = survivors(leaving)
    if #zombies(leaving) == 0 then
        if #left < 2 then return wait_for_players(leaving) end
        draw_first(1)
        left = survivors(leaving)
    end

    if #left == 0 then
        local winner = last and game.player(last)
        end_round(winner and "infection.all_infected|" .. winner:name() or "infection.nobody_left")
        match.show_last_kill()
        return
    end

    if #left == 1 and not last then
        local player = left[1]
        last = player.id
        -- Alone from the beginning, nobody has been outlived yet.
        if began_with > 1 then
            win_round(player)
            player:set_health(math.max(player:health(), setting("max_health")))
            player:refill()
            game.banner("infection.last|" .. player:name(), 4)
            game.sound("assets/sounds/radio.wav", player:position(), 300)
        end
        if setting("infection_marker") > 0 then
            game.marker("last", { player = player, color = "team_1", label = "infection.last_label" })
        end
    end
    show(leaving)
end

local function finish()
    local best, draw = nil, false
    local function compare(a, b)
        local x, y = a.data.wins or 0, b.data.wins or 0
        if x ~= y then return x - y end
        if a:kills() ~= b:kills() then return a:kills() - b:kills() end
        return b:deaths() - a:deaths()
    end
    each(function(player)
        local order = best and compare(player, best) or 1
        if order > 0 then best, draw = player, false elseif order == 0 then draw = true end
    end)
    match.finish(best and not draw and best.id or 0)
end

game.on("MatchStart", function()
    round = 0
    match.goal(0)
    forget_last()
    each(function(player)
        make_survivor(player)
        player.data.wins, player.data.firsts = 0, 0
    end)
    match.phase("waiting", 0)
    game.after(1, function() if phase() == "waiting" then wait_for_players() end end)
end)

game.on("PhaseEnded", function(event)
    if event.phase == "outbreak" then
        if #survivors() >= 2 then outbreak() else wait_for_players() end
    elseif event.phase == "live" then
        local left = survivors()
        for _, player in ipairs(left) do win_round(player) end
        end_round(#left == 1 and "infection.survived_one|" .. left[1]:name() or "infection.survived|" .. #left)
    elseif event.phase == "round_end" then
        if round >= setting("rounds") then finish() else wait_for_players() end
    elseif event.phase == "result" then
        match.restart()
    end
end)

-- ---------- Players ----------

game.on("PlayerJoin", function(event)
    local player = event.player
    if phase() == "waiting" then
        make_survivor(player)
        player:respawn()
        wait_for_players()
    elseif live() then
        -- Too late to survive this one, but nobody has to wait.
        make_zombie(player)
        player:notice("infection.late")
        show()
    else
        make_survivor(player)
    end
end)

game.on("PlayerLeave", function(event)
    local leaving = event.player
    if last == leaving.id then forget_last() end
    if live() then
        check(leaving)
    elseif phase() == "outbreak" and #select(function() return true end, leaving) < 2 then
        wait_for_players(leaving)
    end
end)

game.on("PlayerSpawn", function(event)
    local player = event.player
    local turned = player.data.turned
    player.data.turned = nil
    if not is_zombie(player) then return end
    make_zombie(player)
    local place = player.data.rise
    player.data.rise = nil
    if place and live() then player:set_position(place) end
    if turned and live() then player:notice("infection.first") end
end)

game.on("PlayerDamage", function(event)
    local victim, attacker = event.victim, event.attacker
    if not live() then
        event.cancel = true
    elseif attacker and event.weapon == CLAWS and is_zombie(attacker) and not is_zombie(victim) then
        -- Counted in hits, so shields and power-ups still help.
        event.damage = math.ceil(setting("max_health") / setting("infection_hits"))
    end
end)

game.on("PlayerDeath", function(event)
    local victim, killer = event.victim, event.killer
    if not live() or is_zombie(victim) then return end
    victim.data.zombie, victim.data.turned = true, true
    if killer and is_zombie(killer) and killer ~= victim then
        -- Gets up again where it happened, unless there may be no room to stand.
        if victim:on_ground() and not victim:crouching() then victim.data.rise = victim:position() end
        killer:notice("infection.infected|" .. victim:name())
    end
    victim:notice("infection.you_turn")
    game.sound(pick(TURNS), victim:position(), 40)
    local id = victim.id
    -- The body on the ground is still the one of a survivor.
    game.after(0.5, function()
        local same = game.player(id)
        if same and is_zombie(same) then make_zombie(same) end
    end)
    check()
end)

game.every(STEP, function()
    if not live() then return end
    local now = game.time()
    if setting("infection_ammo") > 0 and now >= next_ammo then
        next_ammo = now + setting("infection_ammo")
        for _, player in ipairs(survivors()) do
            player:refill()
            player:notice("infection.ammo")
        end
    end
    for _, player in ipairs(zombies()) do
        if player:alive() and now >= (player.data.next_groan or 0) then
            if player.data.next_groan then game.sound(pick(GROANS), player:position(), GROAN_REACH) end
            player.data.next_groan = now + 4 + math.random() * 6
        end
    end
end)

-- ---------- Bots ----------

local function nearest(position, list)
    local best, way = nil, 1000000
    for _, player in ipairs(list) do
        local far = distance(position, player:position())
        if far < way then best, way = player, far end
    end
    return best, way
end

-- A dry place far from all zombies, but not on the other side of the map if it can be avoided.
local function safe_place(bot, hunters)
    local water = game.water_level(DRY_TIME)
    local here = bot:position()
    local best, value = nil, -1000000
    for _, place in ipairs(posts) do
        if not water or place.y > water then
            local _, danger = nearest(place, hunters)
            local worth = math.min(danger, 40) - 0.4 * distance(place, here) + math.random() * 8
            if worth > value then best, value = place, worth end
        end
    end
    return best
end

local function direct_bots()
    local prey, hunters = survivors(), select(function(player) return is_zombie(player) and player:alive() end)
    local now = game.time()
    for _, bot in ipairs(hunters) do
        if bot:is_bot() then
            local target = nearest(bot:position(), prey)
            if target then bot:go_to(target:position(), { radius = 1.2, hold = true, hurry = true }) end
        end
    end
    for _, bot in ipairs(prey) do
        if bot:is_bot() then
            local data = bot.data
            local _, danger = nearest(bot:position(), hunters)
            local flees = danger < FLEE
            if not data.post or now >= data.post_until or (flees and not data.flees) then
                data.post = safe_place(bot, hunters)
                data.post_until = now + (flees and 5 or 20 + math.random() * 20)
            end
            data.flees = flees
            if data.post then bot:go_to(data.post, { radius = 1.5, hold = true, hurry = flees }) end
        end
    end
end

game.every(BOT_STEP, function()
    if live() then
        direct_bots()
    elseif phase() == "outbreak" then
        each(function(player)
            if player:is_bot() then player:go_to(nil) end
        end)
    end
end)
