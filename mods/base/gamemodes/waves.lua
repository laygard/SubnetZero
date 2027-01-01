-- Together against bots: all players hold one place, and every wave of attackers is harder than the last one.
--
-- A wave is over when all of its attackers are gone. It is lost when nobody of the defenders is left, or when
-- attackers were alone at the place for too long. Then the same wave comes again, until all tries are used up.

local STEP = 0.25
local BOT_STEP = 0.7
local US, THEM = 1, 2

local PLACES, PLACES_APART = 200, 2   -- places on the map where somebody can start
local MOST_STARTS = 24                -- places that are looked at for one start
local NEAR, FAR = 34, 65              -- wished meters between the place to hold and the entries
local FEWEST_METERS = 20              -- no attacker starts closer to a defender, if the map has room
local GROUP = 9                       -- meters around an entry in which attackers start
local HOME = 12                       -- and around the place to hold for defenders
local BELOW, ABOVE = 1.2, 2.6         -- how much lower or higher somebody may be and still counts
local DRY_TIME = 180                  -- seconds the place should stay above rising water
local BODY_TIME = 2                   -- so long a fallen bot stays down before it comes again
local STRAGGLERS, STRAGGLERS_AFTER = 3, 15 -- the last ones are marked after so many seconds
local LOST_TIME = 30                  -- an attacker who gets no closer for so long starts again somewhere else
local DEFEND = 12                     -- helping bots go for attackers in the circle who are this close
local QUIET = 45                      -- without a hit for so long somebody is in a place where nobody finds them
local RESULT_BANNER = 60              -- seconds, stays below the result until the next match
local HUNTERS = 0.3                   -- share of the attackers that go for the defenders instead of the place
local FIRST_AT_ONCE = 1               -- so many more attackers than defenders are there at the same time in the first wave
local FIRST_AFTER = 2                 -- seconds from the beginning of a wave to the first attacker
local SOONEST, LATEST = 1.5, 4         -- seconds between two of them, half of it in the last wave
local HELPER_SHARE = 0.5              -- a helping bot counts for the size of a wave like so much of a player
local CALM = 4                        -- defenders in the circle recover when nobody has hit them for so many seconds
local MOST_HEALTH = 4                 -- times the health of the first wave
local ENDLESS = 12                    -- without a last wave, weapons and skill are at their best in this one
local BOSS = { health = 7, size = 1.3, speed = 0.8, armor = 100, weapon = "base:mg_heavy" }

-- From weak to strong, as the host numbers them.
local LEVELS = { 5, 0, 1, 2, 4 }
local MIXED, MEDIUM = 3, 3
local RAMP = 1.5                      -- above 1 the first waves differ less than the last ones
local LEVEL_RISE = 1.7                -- from the first to the last wave

-- What attackers carry. Later waves use later lines, always mixed with the one before.
local ARMS = {
    { "base:pistol_standard", "base:pistol_silenced", "base:pistol_revolver", "base:smg_cheap" },
    { "base:smg_cheap", "base:smg_fast", "base:shotgun_sawed", "base:shotgun_pump" },
    { "base:rifle_budget_b", "base:smg_compact", "base:smg_large", "base:shotgun_semi" },
    { "base:rifle_heavy", "base:rifle_heavy", "base:rifle_burst", "base:mg_light", "base:shotgun_auto" },
    { "base:rifle_heavy", "base:rifle_heavy_scoped", "base:mg_medium", "base:shotgun_auto", "base:sniper_light" },
}
local SIDEARM, KNIFE, GRENADE = "base:pistol_standard", "base:knife", "base:grenade_frag"
local GRENADES_FROM, GRENADE_SHARE = 0.3, 0.25

local setting = match.setting
local wave = 0          -- the current one, or the one that comes next
local tries = 0         -- that are left, with the current one
local coming = 0        -- attackers of this wave who have not started yet
local bosses = 0        -- and how many of them are bosses
local began = 0
local next_start = 0
local post = nil        -- the place to hold
local held = 1          -- 1 is safe, 0 is lost
local falling = false   -- only attackers are there
local most_helpers = 0  -- bots that may help without taking the places of the attackers
local places = {}
local entries = {}   -- where attackers come from
local starts = {}    -- the places around each of them
local homes = {}     -- the places around the one to hold
local marked = {}
local last_hit = 0
local last_beep = -100

local function phase() return match.current_phase() end
local function fighting() return phase() == "wave" end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function select(test, leaving)
    local found = {}
    each(function(player)
        if player ~= leaving and test(player) then found[#found + 1] = player end
    end)
    return found
end

local function is_enemy(player) return player.data.enemy == true end

local function defenders(leaving) return select(function(player) return not is_enemy(player) end, leaving) end

local function standing(leaving)
    return select(function(player) return not is_enemy(player) and player:alive() end, leaving)
end

local function enemies(leaving)
    return select(function(player) return is_enemy(player) and player:alive() end, leaving)
end

local function flat_distance(a, b)
    local x, z = a.x - b.x, a.z - b.z
    return math.sqrt(x * x + z * z)
end

local function distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(x * x + y * y + z * z)
end

local function pick(list) return list[math.random(#list)] end

local function nearest(position, players)
    local best, way = nil, math.huge
    for _, player in ipairs(players) do
        local far = distance(position, player:position())
        if far < way then best, way = player, far end
    end
    return best, way
end

local function endless() return setting("waves") < 1 end

-- 0 in the first wave, 1 in the last one.
local function progress()
    local last = endless() and ENDLESS or setting("waves")
    return last <= 1 and 1 or math.min(1, (wave - 1) / (last - 1)) ^ RAMP
end

local function growth() return 1 + setting("waves_growth") / 100 * (wave - 1) end

-- ---------- Places ----------

local function is_dry(place, seconds)
    local water = game.water_level(seconds)
    return not water or place.y > water
end

local function choose_post()
    local found = {}
    for _, zone in ipairs(game.zones("hill")) do
        found[#found + 1] = game.raycast(zone.position, { 0, -1, 0 }, 30).position
    end
    if #found == 0 then found = game.fair_places(5, 22, setting("waves_radius")) end
    if #found == 0 then found = game.places(5, 10) end
    local dry = {}
    for _, place in ipairs(found) do
        if is_dry(place, DRY_TIME) then dry[#dry + 1] = place end
    end
    if #dry == 0 then
        -- These are all above the water that is to come soon. The highest of them stays so for the longest time.
        dry = game.places(20, 5)
        table.sort(dry, function(a, b) return a.y > b.y end)
        dry = { dry[1] or found[1] }
    end
    post = pick(dry)
end

-- What is needed all the time is looked up once per wave: the way from every place would take too long.
local function close_to(middle, meters)
    local list, best, way = {}, middle, math.huge
    for _, place in ipairs(places) do
        local far = distance(place, middle)
        if far <= meters and #list < MOST_STARTS then list[#list + 1] = place end
        if far < way then best, way = place, far end
    end
    if #list == 0 then list[1] = best end
    return list
end

-- Attackers come from one side at first and from up to three later.
local function choose_entries()
    if wave > 1 or #places == 0 then places = game.places(PLACES, PLACES_APART) end
    entries, starts = {}, {}
    local wanted = wave >= 7 and 3 or wave >= 3 and 2 or 1
    local water = game.water_level(60) or -math.huge
    for i = 1, wanted do
        local best, value = nil, -math.huge
        for _, place in ipairs(places) do
            local far = distance(place, post)
            local worth = -math.max(0, NEAR - far) * 3 - math.max(0, far - FAR) + math.random() * 15
            for _, other in ipairs(entries) do worth = worth + math.min(distance(place, other), 40) end
            if place.y > water and worth > value then best, value = place, worth end
        end
        if not best then break end
        entries[i] = best
        starts[i] = close_to(best, GROUP)
    end
    homes = close_to(post, HOME)
end

local function is_free(place, alive)
    for _, player in ipairs(alive) do
        if distance(player:position(), place) < 1.2 then return false end
    end
    return true
end

local function is_seen(place, viewers)
    for _, viewer in ipairs(viewers) do
        local eye = viewer:eye()
        local way = { x = place.x - eye.x, y = place.y + 1.2 - eye.y, z = place.z - eye.z }
        local far = math.sqrt(way.x * way.x + way.y * way.y + way.z * way.z)
        if far < 1 then return true end
        local hit = game.raycast(eye, { way.x / far, way.y / far, way.z / far }, far, viewer)
        if hit.distance > far - 0.6 then return true end
    end
    return false
end

-- Around one of the entries, or anywhere else if defenders are too close. Nobody should see an attacker appear.
local function place_for_enemy()
    if #entries == 0 then return nil end
    local viewers, alive = standing(), select(function(player) return player:alive() end)
    local water = game.water_level(20) or -math.huge
    local second = nil
    -- Every place gets its turn, from a random one on. Few are far enough away on a small map with defenders in its middle,
    -- so picking some at random would often miss them, and nobody would come for seconds.
    local function look(list, looks)
        local from = math.random(#list)
        for i = 0, #list - 1 do
            local place = list[(from + i - 1) % #list + 1]
            local _, danger = nearest(place, viewers)
            if place.y > water and danger >= FEWEST_METERS and is_free(place, alive) then
                second = second or place
                if not is_seen(place, viewers) then return place end
                looks = looks - 1
                if looks == 0 then return nil end
            end
        end
    end
    return look(pick(starts), 12) or look(places, 12) or second
end

local function place_for_defender()
    local hunters, alive = enemies(), select(function(player) return player:alive() end)
    local water = game.water_level(20) or -math.huge
    local best, value = nil, -math.huge
    for _, place in ipairs(homes) do
        if place.y > water and is_free(place, alive) then
            local _, danger = nearest(place, hunters)
            local worth = math.min(danger, 30) + math.random() * 6 - distance(place, post) * 0.3
            if worth > value then best, value = place, worth end
        end
    end
    return best or post
end

-- ---------- Display ----------

local function set_score(team, number) match.add_team_score(team, number - match.team_score(team)) end

local function left_to_beat(leaving) return coming + #enemies(leaving) end

local function show_post()
    if not post then return end
    local color, status = "team_1", "waves.safe"
    if phase() == "wave_lost" or phase() == "result" then
        -- The banner says why it is over. How well the place was held would contradict it.
        status = ""
    elseif held < 1 then
        status = "waves.held|" .. math.ceil(held * 100)
        color = held < 0.5 and "#ff5a3c" or "#ffd23f"
    end
    game.marker("post", {
        position = post, radius = setting("waves_radius"), color = color, label = "waves.post", status = status,
    })
end

local function show(leaving)
    set_score(US, #standing(leaving))
    set_score(THEM, fighting() and left_to_beat(leaving) or 0)
    local title = ""
    if wave > 0 then title = endless() and "waves.wave|" .. wave or "waves.wave_of|" .. wave .. "|" .. math.floor(setting("waves")) end
    each(function(player)
        if player:is_bot() then return end
        player:hud("wave", title)
        player:hud("tries", wave > 0 and "waves.tries|" .. tries or "")
        local back = player.data.back
        local wait = back and not player:alive() and math.max(1, math.ceil(back - game.time()))
        player:hud("back", wait and "waves.back|" .. wait or "")
    end)
end

local function forget_marks()
    for name in pairs(marked) do game.marker(name, nil) end
    marked = {}
end

local function show_entries()
    for i = 1, 3 do
        game.marker("entry_" .. i, entries[i] and { position = entries[i], color = "team_2", label = "waves.entry" } or nil)
    end
end

local function hide_entries()
    for i = 1, 3 do game.marker("entry_" .. i, nil) end
end

local function mark_enemies()
    local now, wanted = game.time(), {}
    local alive = enemies()
    local few = coming == 0 and #alive <= STRAGGLERS and now - began > STRAGGLERS_AFTER
    for _, enemy in ipairs(alive) do
        if enemy.data.boss then
            wanted["enemy_" .. enemy.id] = { player = enemy, color = "#ff5a3c", label = "waves.boss" }
        elseif few then
            wanted["enemy_" .. enemy.id] = { player = enemy, color = "team_2", label = "waves.enemy" }
        end
    end
    for name in pairs(marked) do
        if not wanted[name] then game.marker(name, nil) end
    end
    for name, mark in pairs(wanted) do game.marker(name, mark) end
    marked = wanted
end

-- ---------- Sides ----------

local function make_defender(player)
    local data = player.data
    data.enemy, data.boss = false, false
    if player:team() ~= US then player:set_team(US) end
    player:set_loadout(nil)
    if player:is_bot() then player:set_skill(nil) end
end

local function make_enemy(player)
    player.data.enemy = true
    if player:team() ~= THEM then player:set_team(THEM) end
    if player:alive() then player:bench() end
end

-- How many players the defenders are worth.
local function strength()
    local sum = 0
    for _, player in ipairs(defenders()) do sum = sum + (player:is_bot() and HELPER_SHARE or 1) end
    return sum
end

-- A server has only so many places. Attackers get all they need, or else more of them than the defenders have.
local function count_helpers(leaving)
    local bots = select(function(player) return player:is_bot() end, leaving)
    local players = select(function(player) return not player:is_bot() end, leaving)
    local room = math.max(#bots - setting("waves_at_once"), math.floor((#bots - #players - 1) / 2))
    most_helpers = math.max(0, math.min(setting("waves_helpers"), room))
end

-- Everybody with a connection is a defender, and as many bots as the host wants to help and as there is room for.
local function sort_sides(leaving)
    -- Nobody changes sides in the middle of a wave.
    if not fighting() then count_helpers(leaving) end
    local helpers = most_helpers
    each(function(player)
        if player == leaving then return end
        if not player:is_bot() then
            if is_enemy(player) or player:team() ~= US then make_defender(player) end
            return
        end
        helpers = helpers - 1
        if helpers >= 0 then
            if player.data.enemy ~= false then make_defender(player) end
        elseif player.data.enemy ~= true then
            make_enemy(player)
        end
    end)
end

local function start_defender(player)
    player.data.back = nil
    player:respawn()
end

-- ---------- Attackers ----------

local function skill_level()
    local host, index = setting("bot_skill"), MEDIUM
    if host ~= MIXED then
        for i, level in ipairs(LEVELS) do
            if level == host then index = i end
        end
    end
    -- One below the choice of the host at first, one above it in some bots at the end.
    local level = math.floor(index - 1 + LEVEL_RISE * progress() + math.random())
    return LEVELS[math.max(1, math.min(#LEVELS, level))]
end

local function allowed(list)
    local found = {}
    for _, id in ipairs(list) do
        local weapon = game.weapon(id)
        if weapon and not weapon.banned then found[#found + 1] = id end
    end
    return found
end

local function arms(boss)
    local list = { KNIFE }
    local function add(choice)
        if #choice > 0 then list[#list + 1] = pick(choice) end
    end
    if boss then
        add(allowed { BOSS.weapon })
    else
        local line = math.floor(1 + progress() * (#ARMS - 1) + math.random() * 0.99)
        if math.random() < 0.3 then line = line - 1 end
        add(allowed(ARMS[math.max(1, math.min(#ARMS, line))]))
        if progress() >= GRENADES_FROM and math.random() < GRENADE_SHARE then add(allowed { GRENADE }) end
    end
    local first = list[2] and game.weapon(list[2])
    if not first or first.slot ~= 2 then add(allowed { SIDEARM }) end
    return list
end

local function start_enemy(bot)
    local place = place_for_enemy()
    if not place then return false end
    local data = bot.data
    data.boss = bosses > 0
    if data.boss then bosses = bosses - 1 end
    data.start = place
    data.hunts = not data.boss and math.random() < HUNTERS
    data.closest, data.closer_at = math.huge, game.time()
    coming = coming - 1
    bot:set_skill(skill_level())
    bot:set_loadout(arms(data.boss))
    bot:respawn()
    return true
end

local function equip_enemy(bot)
    -- They do their full damage only in the last wave.
    local start = setting("waves_damage") / 100
    local damage = start + (math.max(1, start) - start) * progress()
    local health = setting("waves_health") * math.min(MOST_HEALTH, 1 + (growth() - 1) / 2)
    if bot.data.boss then
        health = health * BOSS.health * (1 + math.max(0, strength() - 1) * 0.5)
        bot:set_armor(BOSS.armor)
        bot:effect("boss", { seconds = 600, size = BOSS.size, speed = BOSS.speed, damage = damage })
    else
        bot:effect("force", { seconds = 600, damage = damage })
    end
    if not bot.data.boss and progress() > 0.5 and math.random() < progress() - 0.3 then
        bot:set_armor(50)
    end
    bot:set_health(math.floor(health + 0.5))
end

local function bring_enemies()
    local now = game.time()
    if coming <= 0 or now < next_start then return end
    local most = math.min(setting("waves_at_once"), FIRST_AT_ONCE + #defenders() + math.floor(wave / 4))
    if #enemies() >= most then return end
    for _, bot in ipairs(game.players()) do
        if is_enemy(bot) and not bot:alive() and now >= (bot.data.down_until or 0) then
            if start_enemy(bot) then
                next_start = now + (SOONEST + math.random() * (LATEST - SOONEST)) * (1 - progress() / 2)
            else
                next_start = now + 1
            end
            return
        end
    end
end

-- ---------- Waves ----------

local function wait_for_players()
    match.phase("waiting", 0)
    wave, coming = 0, 0
    hide_entries()
    forget_marks()
    each(function(player)
        if is_enemy(player) and player:alive() then player:bench() end
    end)
    show()
end

-- Everybody stands up, gets new ammunition and sees where the next wave comes from.
local function prepare(leaving)
    game.clear_field()
    match.apply_settings()
    sort_sides(leaving)
    coming, bosses, held = 0, 0, 1
    match.phase("break", setting("waves_pause"))
    if not is_dry(post, DRY_TIME) then choose_post() end
    choose_entries()
    forget_marks()
    show_entries()
    show_post()
    each(function(player)
        if player == leaving then return end
        if is_enemy(player) then
            if player:alive() then player:bench() end
        elseif player:alive() then
            -- Also brings the weapons chosen in the meantime.
            player:reset_inventory()
            player:set_health(math.floor(setting("max_health")))
        else
            start_defender(player)
        end
    end)
    show(leaving)
end

local function begin_wave()
    last_hit, falling = game.time(), false
    began, next_start = game.time(), game.time() + FIRST_AFTER
    local players = strength()
    coming = math.max(1, math.floor(setting("waves_enemies") * players * growth() + 0.5))
    local every = setting("waves_boss")
    bosses = every > 0 and wave % every == 0 and 1 + math.floor(players / 5) or 0
    coming = math.max(coming, bosses)
    match.phase("wave", 0)
    game.banner(bosses > 0 and "waves.begins_boss|" .. wave or "waves.begins|" .. wave, 3)
    each(function(player)
        if not is_enemy(player) then player:sound("assets/sounds/radio.wav") end
    end)
    show()
end

local function beaten()
    forget_marks()
    hide_entries()
    if not endless() and wave >= setting("waves") then
        game.banner("waves.won|" .. wave, RESULT_BANNER)
        match.finish(US)
        show_post()
        return
    end
    game.banner("waves.beaten|" .. wave, 4)
    each(function(player)
        if not is_enemy(player) then player:sound("assets/sounds/level_up.wav") end
    end)
    wave = wave + 1
    prepare()
end

local function lost(reason, leaving)
    forget_marks()
    hide_entries()
    coming = 0
    tries = tries - 1
    if tries <= 0 then
        game.banner(reason .. "_over|" .. wave, RESULT_BANNER)
        match.finish(THEM)
        show_post()
        return
    end
    match.phase("wave_lost", setting("end_time"))
    show_post()
    game.banner(reason .. "|" .. tries, setting("end_time"))
    each(function(player)
        player.data.back = nil
        if not is_enemy(player) then player:sound("assets/sounds/level_down.wav") end
    end)
    show(leaving)
end

local function check(leaving)
    if not fighting() then return end
    if #defenders(leaving) == 0 then
        wait_for_players()
    elseif #standing(leaving) == 0 then
        lost("waves.all_down", leaving)
    elseif left_to_beat(leaving) == 0 then
        beaten()
    end
end

local function is_inside(player)
    local position = player:position()
    local above = position.y - post.y
    return above > -BELOW and above < ABOVE and flat_distance(position, post) <= setting("waves_radius")
end

local function watch_post()
    if not is_dry(post, 0) then
        choose_post()
        choose_entries()
        held = 1
        game.banner("waves.moved", 4)
    end
    local ours, theirs = 0, 0
    each(function(player)
        if player:alive() and is_inside(player) then
            if is_enemy(player) then theirs = theirs + 1 else ours = ours + 1 end
        end
    end)
    local seconds = setting("waves_capture")
    falling = theirs > 0 and ours == 0
    if falling then
        held = held - STEP / seconds
        if game.time() - last_beep >= 2 then
            last_beep = game.time()
            game.sound("assets/sounds/beep.wav", post, 300)
            each(function(player)
                if not is_enemy(player) then player:notice("waves.falling") end
            end)
        end
    elseif theirs == 0 then
        held = math.min(1, held + STEP / seconds / 2)
    end
    show_post()
    if held <= 0 then lost("waves.taken") end
end

local function heal_defenders()
    local now, most = game.time(), math.floor(setting("max_health"))
    for _, player in ipairs(standing()) do
        local health = player:health()
        if health < most and now - (player.data.hit_at or 0) > CALM and is_inside(player) then
            local share = (player.data.healed or 0) + setting("waves_heal") * STEP
            player.data.healed = share % 1
            player:set_health(math.min(most, health + math.floor(share)))
        end
    end
end

local function bring_defenders()
    local now = game.time()
    for _, player in ipairs(defenders()) do
        if not player:alive() and player.data.back and now >= player.data.back then start_defender(player) end
    end
end

-- ---------- Events ----------

game.on("MatchStart", function()
    match.goal(0)
    match.attackers(THEM)
    tries = setting("waves_tries")
    marked, entries, starts, places, homes, post, held = {}, {}, {}, {}, {}, nil, 1
    each(function(player) player.data.back = nil end)
    wait_for_players()
end)

game.on("PhaseEnded", function(event)
    if event.phase == "break" then
        begin_wave()
    elseif event.phase == "wave_lost" then
        prepare()
    elseif event.phase == "result" then
        match.restart()
    end
end)

game.on("PlayerJoin", function(event)
    local player = event.player
    sort_sides()
    if is_enemy(player) then return end
    if fighting() then
        player.data.back = game.time() + math.min(setting("waves_return"), 5)
        if setting("waves_return") <= 0 then player.data.back = nil end
    elseif phase() ~= "result" and post then
        start_defender(player)
    end
    show()
end)

game.on("PlayerLeave", function(event)
    local leaving = event.player
    if not fighting() then return end
    -- Somebody else comes in the place of an attacker who has not been beaten.
    if is_enemy(leaving) and leaving:alive() then
        coming = coming + 1
        if leaving.data.boss then bosses = bosses + 1 end
    end
    check(leaving)
end)

game.on("PlayerSpawn", function(event)
    local player = event.player
    if is_enemy(player) then
        if player.data.start then player:set_position(player.data.start) end
        equip_enemy(player)
    elseif post then
        player:set_position(place_for_defender())
    end
end)

game.on("PlayerDamage", function(event)
    if not fighting() then
        event.cancel = true
        return
    end
    last_hit = game.time()
    event.victim.data.hit_at = last_hit
end)

game.on("PlayerDeath", function(event)
    local victim = event.victim
    if not fighting() then return end
    if is_enemy(victim) then
        victim.data.down_until = game.time() + BODY_TIME
        if victim.data.boss then game.banner("waves.boss_down", 3) end
    elseif setting("waves_return") > 0 then
        victim.data.back = game.time() + setting("waves_return")
    end
    check()
    if fighting() then show() end
end)

game.every(STEP, function()
    local now = phase()
    if now == "waiting" then
        -- One step for each, because looking at a whole map takes a while. Usually nobody is there yet.
        if not post then
            choose_post()
            return
        end
        if #places == 0 then
            places = game.places(PLACES, PLACES_APART)
            return
        end
        sort_sides()
        if #defenders() > 0 then
            wave = 1
            prepare()
        end
        return
    end
    if now == "break" then
        if #defenders() == 0 then
            wait_for_players()
            return
        end
        -- Bots that have come in the meantime can be needed as helpers.
        sort_sides()
        for _, player in ipairs(defenders()) do
            if not player:alive() then start_defender(player) end
        end
        return
    end
    if now ~= "wave" then return end
    watch_post()
    if not fighting() then return end
    heal_defenders()
    bring_defenders()
    bring_enemies()
    mark_enemies()
    if #entries > 0 and game.time() - began > 10 then hide_entries() end
    show()
end)

-- ---------- Bots ----------

local function lead_helper(bot, hunters)
    local target, danger = nearest(bot:position(), hunters)
    if target and danger < DEFEND and is_inside(target) then
        bot:go_to(target:position(), { radius = 1.2, hold = true })
    else
        bot:go_to(post, { radius = setting("waves_radius") * 0.8, hold = true })
    end
end

local function lead_enemy(bot, prey)
    local data, here, now = bot.data, bot:position(), game.time()
    local far = distance(here, post)
    local target, danger = nearest(here, prey)
    if far < data.closest - 1 or (falling and is_inside(bot)) or (now - last_hit < QUIET and (far < setting("waves_radius") + 2 or danger < 15)) then
        data.closest, data.closer_at = math.min(data.closest, far), now
    elseif now - data.closer_at > LOST_TIME then
        local place = place_for_enemy()
        data.closest, data.closer_at = math.huge, now
        if place then bot:set_position(place) end
    end
    -- Inside the circle a wall may be between both sides. Whoever only waited there would wait forever.
    if target and (data.hunts or (is_inside(bot) and is_inside(target))) then
        bot:go_to(target:position(), { radius = 1.2, hold = true })
    else
        bot:go_to(post, { radius = setting("waves_radius") * 0.7, hold = true })
    end
end

game.every(BOT_STEP, function()
    if not post then return end
    local prey, hunters = standing(), enemies()
    each(function(bot)
        if not bot:is_bot() or not bot:alive() then return end
        if is_enemy(bot) then
            if fighting() then lead_enemy(bot, prey) else bot:go_to(nil) end
        else
            lead_helper(bot, hunters)
        end
    end)
end)
