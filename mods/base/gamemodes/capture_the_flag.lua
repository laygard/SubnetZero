-- Capture the Flag: take the flag of the others and bring it to your own.
--
-- Works on every map. The zones "flag_1" (blue) and "flag_2" (red) say where the flags stand. Without both of them
-- the game looks for an open place on the side of each team, and lets everybody start there.

local STEP = 0.1
local REACH = 1.2             -- meters to a flag that count as a touch
local BELOW, ABOVE = 1.6, 2.2 -- how much lower or higher somebody may be
local HIGH = 2.4              -- of the flag, its origin lies in the middle
local BASE_RADIUS = 1.6       -- of the ring on the ground
local OPEN = 3                -- meters around a flag that should be free
local DEEPEST = 40            -- further down there is nothing but the end of the world

local FLAG, STAND, CARRIED = "assets/props/flag.glb", "assets/props/flag_stand.glb", "assets/props/flag_carried.glb"
local COLORS = { "team_1", "team_2" }

local setting = match.setting
-- For each team: home (place), state ("home", "carried" or "dropped"), place, carrier (player id), back_at (time), pole and stand (objects)
local flags = {}
local own_ends = false        -- the map has no sides, so the teams start around their flags

local IMPATIENT = 150         -- seconds without a point until nobody stays at home any more
local last_point = 0

local function running() return match.current_phase() == "running" end
local function other(team) return 3 - team end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function flat_distance(a, b)
    local x, z = a.x - b.x, a.z - b.z
    return math.sqrt(x * x + z * z)
end

local function touches(position, place)
    local height = position.y - place.y
    return flat_distance(position, place) <= REACH and height > -BELOW and height < ABOVE
end

local function add_money(player, amount)
    player:set_money(math.max(0, math.min(player:money() + amount, setting("max_money"))))
end

-- ---------- What everybody sees and hears ----------

-- The own team and the others get different words and sounds.
local function tell(team, own, others, name, good)
    each(function(player)
        local mine = player:team() == team
        player:notice((mine and own or others) .. "|" .. name)
        player:sound(mine == good and "assets/sounds/level_up.wav" or "assets/sounds/level_down.wav", 0.7)
    end)
end

local function show(team)
    local flag = flags[team]
    local mark = { position = flag.place, color = COLORS[team], label = "flag.name_" .. team }
    if flag.state == "home" then
        mark.radius = BASE_RADIUS
    elseif flag.state == "carried" then
        mark.player = game.player(flag.carrier)
        mark.status = "flag.carried_" .. team .. "|" .. (mark.player and mark.player:name() or "?")
    else
        mark.status = "flag.dropped_" .. team .. "|" .. math.max(0, math.ceil(flag.back_at - game.time()))
    end
    game.marker("flag_" .. team, (flag.state == "home" or setting("flag_markers") == 1) and mark or nil)
    -- Without its flag the home still has to be found.
    game.marker("home_" .. team, flag.state ~= "home" and { position = flag.home, radius = BASE_RADIUS, color = COLORS[team], label = "flag.home_" .. team } or nil)
end

local function remove(object)
    if object and object:exists() then object:remove() end
end

-- Objects disappear after an hour at the latest, a match may take longer.
local function build(team)
    local flag = flags[team]
    if not (flag.stand and flag.stand:exists()) then
        flag.stand = game.spawn {
            model = STAND, position = { flag.home.x, flag.home.y + 0.1, flag.home.z }, size = { 0.9, 0.2, 0.9 }, color = COLORS[team], lifetime = 3600,
        }
    end
    if flag.state ~= "carried" and not (flag.pole and flag.pole:exists()) then
        local lies = flag.state == "dropped"
        flag.pole = game.spawn {
            model = FLAG, position = { flag.place.x, flag.place.y + HIGH / 2 + (lies and -0.05 or 0.06), flag.place.z }, size = { 0.5, HIGH, 0.5 },
            color = COLORS[team], rotation = { lies and 13 or 0, math.random(0, 359), lies and 9 or 0 }, lifetime = 3600,
        }
    end
end

-- ---------- The way of a flag ----------

local function change(team, state, place, carrier)
    local flag = flags[team]
    remove(flag.pole)
    local before = flag.carrier and game.player(flag.carrier)
    if before then
        before:wear("flag", nil)
        before:hud("flag", "")
        before:effect("flag", nil)
    end
    flag.pole, flag.state, flag.place, flag.carrier = nil, state, place, carrier and carrier.id
    if carrier then
        carrier:wear("flag", { model = CARRIED, color = COLORS[team] })
        carrier:hud("flag", "flag.you_carry")
        if setting("flag_speed") ~= 100 then carrier:effect("flag", { seconds = 600, speed = setting("flag_speed") / 100 }) end
    end
    build(team)
    show(team)
end

local function take(player)
    local team = other(player:team())
    change(team, "carried", player:position(), player)
    tell(team, "flag.stolen", "flag.taken", player:name(), false)
end

local function bring_home(team, player)
    change(team, "home", flags[team].home)
    if player then
        tell(team, "flag.returned", "flag.returned_other", player:name(), true)
    else
        tell(team, "flag.back", "flag.back_other", "", true)
    end
    game.sound("assets/sounds/radio.wav", flags[team].home, 40)
end

local function drop(team)
    local flag = flags[team]
    local from = flag.place
    local ground = game.raycast({ from.x, from.y + 0.5, from.z }, { 0, -1, 0 }, DEEPEST)
    if not ground.hit then return bring_home(team) end
    local place = ground.position
    -- Somebody else stands in the way.
    if ground.player then place = ground.player:position() end
    flag.back_at = game.time() + setting("flag_return")
    change(team, "dropped", place)
    tell(team, "flag.lost_own", "flag.lost_other", "", true)
end

local function finish()
    local first, second = match.team_score(1), match.team_score(2)
    match.finish(first == second and 0 or first > second and 1 or 2)
end

local function capture(player)
    local team = player:team()
    change(other(team), "home", flags[other(team)].home)
    match.add_team_score(team, 1)
    last_point = game.time()
    if setting("shop") == 1 then add_money(player, setting("flag_money")) end
    game.banner("flag.captured_" .. team .. "|" .. player:name(), 3)
    each(function(someone)
        -- Everybody hears the fanfare that he has chosen in the options instead of this one.
        someone:sound(someone:team() == team and "assets/sounds/fanfare_royal.ogg" or "assets/sounds/level_down.wav", 1)
    end)
    if match.team_score(team) >= setting("flag_captures") then finish() end
end

-- ---------- Bots ----------

local WISHES = {
    { money = 3300, "base:rifle_allround", "base:rifle_heavy", "base:rifle_burst", "base:rifle_silenced", "base:mg_light" },
    { money = 1900, "base:rifle_budget", "base:rifle_budget_b", "base:smg_compact", "base:smg_fast", "base:shotgun_semi", "base:shotgun_pump" },
    { money = 1000, "base:smg_cheap", "base:shotgun_sawed", "base:pistol_revolver" },
}

local function shop_for(bot)
    for _, wish in ipairs(WISHES) do
        if bot:money() >= wish.money then
            local first = math.random(#wish)
            for i = 0, #wish - 1 do
                if bot:buy(wish[(first + i - 1) % #wish + 1]) then break end
            end
            break
        end
    end
    if bot:money() >= 650 then bot:buy("base:vest") end
    if bot:money() >= 300 then bot:buy("base:grenade_frag") end
    if bot:money() >= 200 and math.random(2) == 1 then bot:buy("base:grenade_flash") end
end

-- A place of its own for every bot around something, the same one as long as that does not move much.
local function post(bot, place, role, from, to)
    local data = bot.data
    if data.post_role ~= role or not data.post_at or flat_distance(data.post_at, place) > 3 or math.abs(data.post_at.y - place.y) > 2 then
        local angle, way = math.random() * 2 * math.pi, from + math.random() * (to - from)
        data.post_at, data.post_role = place, role
        data.post = { x = place.x + math.cos(angle) * way, y = place.y, z = place.z + math.sin(angle) * way }
    end
    return data.post
end

local function follow(bot, place, role, radius)
    -- Always a little behind, but a new way for every step would be no way at all.
    local data = bot.data
    if data.post_role ~= role or not data.post_at or flat_distance(data.post_at, place) > 2.5 or math.abs(data.post_at.y - place.y) > 1.5 then
        data.post_at, data.post_role, data.post = place, role, place
    end
    bot:go_to(data.post, { radius = radius, hold = true })
end

local WAVE_SHARE = 0.7        -- of all attackers have to be there before they leave
local WAVE_WAIT = 6           -- seconds, then they leave anyway
local RALLY_TRIES, RALLY_LOOKS, RALLY_FAR, EYES = 150, 15, 16, 1.5
local DETOURS = 0.45          -- of the waves do not take the shortest way

local function attack(bot, goal, takes)
    local data = bot.data
    if data.detour and flat_distance(bot:position(), data.detour) < 5 then data.detour = nil end
    if data.detour then
        bot:go_to(data.detour, { radius = 3, hold = true, hurry = data.runs })
    else
        -- Some waves run through without looking around. The last meters are no place for a long fight for whoever takes the flag.
        local near = flat_distance(bot:position(), goal) < 18
        bot:go_to(goal, { radius = 0.4, hold = true, hurry = takes and near or data.runs and not near })
    end
end

-- One after the other they would only die one after the other. So they meet at home and leave together.
local waves = {}

-- Nobody waits where the others could see him from their flag.
local function rally_place(team)
    local home, danger = flags[team].home, flags[other(team)].home
    local near = {}
    for _, place in ipairs(game.places(RALLY_TRIES, 1)) do
        local way = flat_distance(place, home)
        if way > 2 and way < RALLY_FAR then table.insert(near, { place = place, way = way }) end
    end
    table.sort(near, function(a, b) return a.way < b.way end)
    for i = 1, math.min(#near, RALLY_LOOKS) do
        local place = near[i].place
        local x, y, z = danger.x - place.x, danger.y - place.y, danger.z - place.z
        local length = math.sqrt(x * x + y * y + z * z)
        if game.raycast({ place.x, place.y + EYES, place.z }, { x / length, y / length, z / length }, length).hit then return place end
    end
    return home
end

local function gather(team, waiting, attackers)
    if #waiting == 0 then
        waves[team] = nil
        return
    end
    waves[team] = waves[team] or game.time()
    if #waiting < math.ceil(attackers * WAVE_SHARE) and game.time() - waves[team] < WAVE_WAIT then
        for _, bot in ipairs(waiting) do bot:go_to(post(bot, flags[team].rally or flags[team].home, "gather", 0, 2), { radius = 1.5, hold = true }) end
        return
    end
    waves[team] = nil
    -- Not always the shortest way, but all of them the same one.
    local detour = math.random() < DETOURS and game.places(1, 0)[1] or nil
    local runs = math.random() < 0.6
    for _, bot in ipairs(waiting) do
        bot.data.goes, bot.data.detour, bot.data.runs = true, detour, runs
        attack(bot, flags[other(team)].home)
    end
end

local function nearest(bots, place, count)
    local sorted = {}
    for i, bot in ipairs(bots) do sorted[i] = { bot = bot, way = flat_distance(bot:position(), place) } end
    table.sort(sorted, function(a, b) return a.way < b.way end)
    local chosen = {}
    for i = 1, math.min(count, #sorted) do
        chosen[i] = sorted[i].bot
        for k, bot in ipairs(bots) do
            if bot == sorted[i].bot then
                table.remove(bots, k)
                break
            end
        end
    end
    return chosen
end

local function direct_team(team, bots, attackers)
    local own, theirs = flags[team], flags[other(team)]
    local size = #bots
    for i = #bots, 1, -1 do
        if bots[i].id == theirs.carrier then
            -- Home, and there it waits until the own flag is back.
            bots[i]:go_to(own.home, { radius = 0.6, hold = true, hurry = true })
            table.remove(bots, i)
        end
    end
    if own.state == "dropped" then
        for _, bot in ipairs(nearest(bots, own.place, math.ceil(size / 3))) do bot:go_to(own.place, { radius = 0.4, hold = true, hurry = true }) end
    elseif own.state == "carried" then
        for _, bot in ipairs(nearest(bots, own.place, math.ceil(size / 3))) do follow(bot, own.place, "chase", 1.5) end
    end
    if theirs.state == "dropped" then
        for _, bot in ipairs(nearest(bots, theirs.place, math.ceil(size / 3))) do bot:go_to(theirs.place, { radius = 0.4, hold = true, hurry = true }) end
    elseif theirs.state == "carried" then
        for _, bot in ipairs(nearest(bots, theirs.place, math.ceil(size / 2))) do follow(bot, theirs.place, "escort", 4) end
    end
    -- Two go for the flag, the others keep its owners busy.
    local thieves = {}
    if theirs.state == "home" then
        local going = {}
        for _, bot in ipairs(bots) do
            if bot.data.goes and not bot.data.defends then table.insert(going, bot) end
        end
        for _, bot in ipairs(nearest(going, theirs.home, 2)) do thieves[bot.id] = true end
    end
    -- By their number and not by their place in the list, so that nobody changes its mind all the time.
    local waiting = {}
    for _, bot in ipairs(bots) do
        if bot.data.defends then
            bot:go_to(post(bot, own.home, "guard", 2, 8), { radius = 2, hold = true })
        elseif theirs.state == "home" then
            if bot.data.goes then attack(bot, theirs.home, thieves[bot.id]) else table.insert(waiting, bot) end
        else
            bot:go_to(post(bot, theirs.home, "ambush", 3, 9), { radius = 2, hold = true })
        end
    end
    gather(team, waiting, attackers)
end

local function direct_bots()
    local teams, count, attackers = { {}, {} }, { 0, 0 }, { 0, 0 }
    -- Equal teams would only guard their flags until the time is over.
    local impatient = game.time() - last_point > IMPATIENT
    each(function(player)
        local team = player:team()
        if not player:is_bot() or not teams[team] then return end
        count[team] = count[team] + 1
        player.data.defends = count[team] % 3 == 0 and not impatient
        if not player.data.defends then attackers[team] = attackers[team] + 1 end
        if player:alive() then table.insert(teams[team], player) end
    end)
    for team = 1, 2 do direct_team(team, teams[team], attackers[team]) end
end

-- ---------- Match ----------

local function set_side(player)
    local team = player:team()
    if not flags[team] then return end
    player:set_spawn_group(own_ends and "" or team == 2 and "attack" or "defend")
    player:set_spawn_near(flags[team].home)
end

local function find_homes()
    local first, second = game.zones("flag_1")[1], game.zones("flag_2")[1]
    own_ends = first ~= nil and second ~= nil
    if first and second then
        local function ground(zone) return game.raycast(zone.position, { 0, -1, 0 }, 30).position end
        return { ground(first), ground(second) }
    end
    return game.team_places(OPEN)
end

game.on("MatchStart", function()
    match.goal(setting("flag_captures"))
    local homes = find_homes()
    for _, flag in ipairs(flags) do
        remove(flag.pole)
        remove(flag.stand)
    end
    flags = {}
    if #homes < 2 then
        print("no place for two flags on this map")
        return
    end
    for team = 1, 2 do flags[team] = { home = homes[team], place = homes[team], state = "home", back_at = 0 } end
    for team = 1, 2 do
        build(team)
        show(team)
    end
    each(function(player)
        set_side(player)
        player:set_money(0)
        player:hud("flag", "")
    end)
    -- Searching takes a moment, so not everything at once.
    for team = 1, 2 do
        local flag = flags[team]
        game.after(team * 0.3, function()
            if flags[team] == flag then flag.rally = rally_place(team) end
        end)
    end
    last_point = game.time()
    match.phase("running", setting("flag_minutes") * 60)
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then finish() elseif event.phase == "result" then match.restart() end
end)

-- What one player does to the flags right now.
local function check(player)
    local team = player:team()
    if not flags[team] or not player:alive() then return end
    local position = player:position()
    local own, theirs = flags[team], flags[other(team)]
    if own.state == "dropped" and setting("flag_touch") == 1 and touches(position, own.place) then bring_home(team, player) end
    if theirs.state ~= "carried" and touches(position, theirs.place) then take(player) end
    if theirs.carrier == player.id and touches(position, own.home) then
        if own.state == "home" or setting("flag_home") == 0 then
            capture(player)
        elseif not player.data.waits then
            player.data.waits = true
            player:notice("flag.wait")
        end
    else
        player.data.waits = nil
    end
end

game.every(STEP, function()
    if not running() or #flags < 2 then return end
    each(set_side)
    for team, flag in ipairs(flags) do
        if flag.state == "carried" then
            local carrier = game.player(flag.carrier)
            if not carrier or not carrier:alive() or carrier:team() == team then
                drop(team)
            else
                flag.place = carrier:position()
            end
        elseif flag.state == "dropped" then
            if game.time() >= flag.back_at then bring_home(team) else show(team) end
        end
        build(team)
    end
    for _, player in ipairs(game.players()) do
        check(player)
        if not running() then return end
    end
end)

game.every(0.5, function()
    if running() and #flags == 2 then direct_bots() end
end)

-- Right away and not with the next step, because the next life may begin before.
local function let_go(player)
    for team, flag in ipairs(flags) do
        if flag.state == "carried" and flag.carrier == player.id then drop(team) end
    end
end

game.on("PlayerLeave", function(event) let_go(event.player) end)

game.on("PlayerJoin", function(event) set_side(event.player) end)

game.on("TeamChanged", function(event)
    let_go(event.player)
    set_side(event.player)
end)

game.on("PlayerSpawn", function(event)
    local player = event.player
    let_go(player)
    player.data.detour, player.data.goes = nil, nil
    if setting("shop") == 0 then return end
    add_money(player, setting("life_money"))
    player:set_shop(true)
    -- Belongs to this life only.
    local life = (player.data.life or 0) + 1
    player.data.life = life
    local id = player.id
    local function in_this_life(seconds, action)
        game.after(seconds, function()
            local same = game.player(id)
            if same and same.data.life == life then action(same) end
        end)
    end
    if player:is_bot() then in_this_life(0.2 + math.random() * 0.4, shop_for) end
    in_this_life(setting("shop_time"), function(same) same:set_shop(false) end)
end)

game.on("PlayerDeath", function(event)
    local victim, killer = event.victim, event.killer
    let_go(victim)
    if setting("shop") == 0 or not killer or killer == victim then return end
    if killer:team() == victim:team() then return add_money(killer, -setting("kill_money")) end
    local info = event.weapon and game.weapon(event.weapon)
    add_money(killer, info and info.kill_reward or setting("kill_money"))
end)
