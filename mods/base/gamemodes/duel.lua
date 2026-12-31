-- One against one: a tournament of short duels, everybody else watches.
--
-- All players are drawn into a tree. Whoever wins enough rounds of a duel goes on, and the winner of the final wins
-- the match. A duel takes place inside a ring somewhere on the map, which gets smaller so that nobody can hide.
-- With a number of players that does not fit, some go on without a duel in the first round.

local STEP = 0.5
local BOT_STEP = 0.7
local PLACES, PLACES_APART = 260, 1.5 -- places on the map where a duel can start
local RINGS, RINGS_APART, RING_OPEN = 8, 14, 5 -- open places that can be the middle of a ring
local FLAT = 3                -- meters by which both starts may be higher or lower than the middle
local EDGE = 0.92             -- share of the ring in which somebody may start
local PAIRS = 60              -- pairs of places that are looked at for one duel
local SMALLEST = 4            -- meters of the ring at the end of a round
local SHRINK_FROM = 0.4       -- share of the time after which it begins to shrink
local DRY_TIME = 20           -- seconds the ring should stay above rising water after the end of a round
local SEARCH = 8              -- a bot looks around for so many seconds before it knows where the other one is
local ROUND_PAUSE, DUEL_PAUSE = 3, 7 -- seconds after a round, and after the last one of a duel with its replay
local CHAMPION = 8            -- seconds the finished tree can be seen
local NEWCOMERS = 3           -- the draw waits until nobody has come for so many seconds
local LONGEST_SIGNUP = 45     -- but not longer than this, unless the host wants it
local NEXT_SIGNUP = 5         -- between two tournaments everybody is there already
local DRAWS = 2               -- rounds without a winner in a row, then luck decides
local PISTOL_ROUND = 0.2      -- share of the rounds with nothing but a pistol
local MOST = 128              -- players of one tournament
local FIRST_COLOR, SECOND_COLOR = "team_1", "team_2"

local MAIN = { rifle = true, smg = true, shotgun = true, machinegun = true, sniper = true }
local SIDEARM, KNIFE = "base:pistol_standard", "base:knife"
local GRENADES = { "base:grenade_frag", "base:grenade_flash", "base:grenade_smoke", "base:grenade_fire" }

local setting = match.setting
local entrants = {}      -- everybody in the tree: id, name, bot, gone
local rounds = {}        -- rounds[r][i] is a duel: first and second are entrants, wins of both, winner 1 or 2
local current = nil      -- the duel that is fought
local places = {}
local ring = nil         -- { middle, radius, starts }
local began = 0
local draws = 0
local swapped = false
local last_arms = nil
local newest = 0         -- when the last player came
local signup_began = 0
local first_tournament = true

local function phase() return match.current_phase() end
local function fighting() return phase() == "duel" end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function flat_distance(a, b)
    local x, z = a.x - b.x, a.z - b.z
    return math.sqrt(x * x + z * z)
end

local function pick(list) return list[math.random(#list)] end

local function shuffle(list)
    for i = #list, 2, -1 do
        local other = math.random(i)
        list[i], list[other] = list[other], list[i]
    end
    return list
end

-- ---------- The tree ----------

local function player_of(entrant)
    if not entrant or entrant.gone then return nil end
    return game.player(entrant.id)
end

local function entrant_of(player)
    for _, entrant in ipairs(entrants) do
        if entrant.id == player.id and not entrant.gone then return entrant end
    end
    return nil
end

local function wins_needed(duel) return duel.round == #rounds and setting("duel_final_wins") or setting("duel_wins") end

-- Where the winner of a duel plays next, and on which side.
local function next_of(duel)
    local following = rounds[duel.round + 1]
    if not following then return nil end
    return following[math.floor((duel.number + 1) / 2)], duel.number % 2 == 1 and "first" or "second"
end

local function show_tree(open)
    local index, players, duels = {}, {}, {}
    for i, entrant in ipairs(entrants) do
        index[entrant] = i
        players[i] = { id = entrant.gone and 0 or entrant.id, name = entrant.name }
    end
    for _, round in ipairs(rounds) do
        for _, duel in ipairs(round) do
            duels[#duels + 1] = {
                round = duel.round, first = index[duel.first], second = index[duel.second], bye = duel.bye,
                first_wins = duel.first_wins, second_wins = duel.second_wins, winner = duel.winner or 0, live = duel == current,
            }
        end
    end
    match.bracket(#duels > 0 and { players = players, duels = duels, open = open } or nil)
end

local function decide(duel, winner)
    duel.winner = winner
    local following, side = next_of(duel)
    if following then following[side] = winner == 1 and duel.first or duel.second end
end

-- Order in which the places of the first round are filled, so that neighbours come as late as possible: 1 3 2 4.
local function spread(size)
    local order = { 1 }
    while #order < size do
        local longer, now = {}, #order
        for _, place in ipairs(order) do longer[#longer + 1] = place * 2 - 1 end
        for i = 1, now do longer[#longer + 1] = longer[i] + 1 end
        order = longer
    end
    return order
end

-- Players meet bots first and each other later. Whoever goes on without a duel is a bot, if there are any.
local function draw()
    local humans, bots = {}, {}
    each(function(player)
        local entrant = { id = player.id, name = player:name(), bot = player:is_bot() }
        local list = entrant.bot and bots or humans
        list[#list + 1] = entrant
    end)
    shuffle(humans)
    shuffle(bots)
    -- More do not fit into the tree, they watch this time.
    while #humans + #bots > MOST do table.remove(#bots > 0 and bots or humans) end
    entrants, rounds, current = {}, {}, nil
    local number = #humans + #bots
    local size, depth = 2, 1
    while size < number do size, depth = size * 2, depth + 1 end
    for round = 1, depth do
        rounds[round] = {}
        for i = 1, size / 2 ^ round do
            rounds[round][i] = { round = round, number = i, first_wins = 0, second_wins = 0 }
        end
    end
    -- Both halves of the tree get equally many of them.
    local order = spread(size / 2)
    local byes = size - number
    for i = #order, #order - byes + 1, -1 do
        local duel = rounds[1][order[i]]
        duel.bye = true
        duel.first = table.remove(bots) or table.remove(humans)
    end
    local open = {}
    for i = 1, #order - byes do open[i] = rounds[1][order[i]] end
    for _, side in ipairs { "first", "second" } do
        for _, duel in ipairs(open) do duel[side] = table.remove(humans) or table.remove(bots) end
    end
    for _, duel in ipairs(rounds[1]) do
        entrants[#entrants + 1] = duel.first
        if duel.second then entrants[#entrants + 1] = duel.second end
    end
    for _, duel in ipairs(rounds[1]) do
        if duel.bye then decide(duel, 1) end
    end
end

-- Somebody new takes the place of somebody who has left, or plays against somebody who had no opponent.
local function take_place(player)
    if #rounds == 0 or entrant_of(player) or phase() == "duel_champion" or phase() == "result" then return end
    local free = nil
    for _, entrant in ipairs(entrants) do
        -- Leaving and coming back is no second chance.
        if entrant.gone and entrant.out and entrant.name == player:name() and not player:is_bot() then return end
        if entrant.gone and not entrant.out and (not free or entrant.name == player:name()) then free = entrant end
    end
    if free then
        free.id, free.name, free.bot, free.gone = player.id, player:name(), player:is_bot(), false
        return
    end
    for _, duel in ipairs(rounds[1]) do
        local following, side = next_of(duel)
        if duel.bye and following and following ~= current and not following.winner then
            local entrant = { id = player.id, name = player:name(), bot = player:is_bot() }
            entrants[#entrants + 1] = entrant
            duel.second, duel.bye, duel.winner = entrant, nil, nil
            following[side] = nil
            return
        end
    end
end

local function anybody_watches()
    for _, player in ipairs(game.players()) do
        if not player:is_bot() then return true end
    end
    return false
end

-- Decides what needs no duel, and returns the next one that does. Nothing if the tournament is over.
local function next_duel()
    for _, round in ipairs(rounds) do
        for _, duel in ipairs(round) do
            if not duel.winner then
                local first, second = player_of(duel.first), player_of(duel.second)
                if first and second then
                    if not (first:is_bot() and second:is_bot() and setting("duel_bots") >= 0.5 and anybody_watches()) then return duel end
                    local winner, needed = math.random(2), wins_needed(duel)
                    duel.first_wins = winner == 1 and needed or math.random(0, needed - 1)
                    duel.second_wins = winner == 2 and needed or math.random(0, needed - 1)
                    decide(duel, winner)
                else
                    decide(duel, (first or not second) and 1 or 2)
                end
                local loser = duel.winner == 1 and duel.second or duel.first
                if loser then loser.out = true end
            end
        end
    end
    return nil
end

local function champion()
    local final = rounds[#rounds][1]
    return final.winner == 1 and final.first or final.second
end

-- ---------- The ring ----------

local function is_dry(place, seconds)
    local water = game.water_level(seconds)
    return not water or place.y > water
end

local function is_seen(from, to)
    local eye = { x = from.x, y = from.y + 1.6, z = from.z }
    local way = { x = to.x - from.x, y = to.y - from.y, z = to.z - from.z }
    local far = math.sqrt(way.x * way.x + way.y * way.y + way.z * way.z)
    return far < 0.1 or not game.raycast(eye, { way.x / far, way.y / far, way.z / far }, far).hit
end

-- Two places on opposite sides, equally far from the middle, best without seeing each other.
local function find_starts(middle, radius)
    local near = {}
    for _, place in ipairs(places) do
        if flat_distance(place, middle) <= radius * EDGE and math.abs(place.y - middle.y) <= FLAT and is_dry(place, setting("duel_time") + DRY_TIME) then
            near[#near + 1] = place
        end
    end
    if #near < 2 then return nil, -math.huge end
    local best, value = nil, -math.huge
    for _ = 1, PAIRS do
        local a, b = pick(near), pick(near)
        local worth = flat_distance(a, b) - math.abs(flat_distance(a, middle) - flat_distance(b, middle)) * 1.5 - math.abs(a.y - b.y) * 2
        -- Only looked at if it could make the difference.
        if a ~= b and worth + radius > value then
            if not is_seen(a, b) then worth = worth + radius end
            if worth > value then best, value = { a, b }, worth end
        end
    end
    return best, value
end

local function choose_ring()
    if #places == 0 then places = game.places(PLACES, PLACES_APART) end
    local radius = setting("duel_radius")
    local middles = {}
    for _, middle in ipairs(shuffle(game.fair_places(RINGS, RINGS_APART, RING_OPEN))) do
        if is_dry(middle, setting("duel_time") + DRY_TIME) then middles[#middles + 1] = middle end
    end
    -- On a small map or with much water there may be none of them.
    for _ = 1, 4 do middles[#middles + 1] = pick(places) end
    local best, value = nil, -math.huge
    for i = 1, #middles do
        local starts, worth = find_starts(middles[i], radius)
        if starts and worth > value then best, value = { middle = middles[i], starts = starts }, worth end
        -- The first good one is taken, so that the duels wander over the map.
        if best and value > radius * 2.2 then break end
    end
    if not best then
        local dry = game.places(2, radius / 2)
        best = { middle = dry[1], starts = { dry[1], dry[2] or dry[1] } }
    end
    best.radius = radius
    ring = best
end

local function show_ring()
    game.marker("ring", { position = ring.middle, radius = ring.radius, color = "#ffd23f", label = "duel.ring" })
end

local function hide_marks()
    for _, name in ipairs { "ring", "first", "second" } do game.marker(name, nil) end
end

local function shrink()
    local time = setting("duel_time")
    local over = (game.time() - began) / time
    if setting("duel_shrink") < 0.5 or over < SHRINK_FROM then return end
    local from = setting("duel_radius")
    local radius = math.max(SMALLEST, from - (from - SMALLEST) * (over - SHRINK_FROM) / (0.95 - SHRINK_FROM))
    -- In whole meters, every change is a new ring for everybody.
    radius = math.ceil(radius)
    if radius < ring.radius then
        ring.radius = radius
        show_ring()
    end
end

-- ---------- Weapons ----------

local function allowed(ids)
    local found = {}
    for _, id in ipairs(ids) do
        local weapon = game.weapon(id)
        if weapon and not weapon.banned and not weapon.party then found[#found + 1] = id end
    end
    return found
end

local function choose_arms()
    if setting("duel_weapons") < 0.5 then return nil end
    local main, side = {}, {}
    for _, id in ipairs(allowed(game.weapons())) do
        local weapon = game.weapon(id)
        if weapon.slot == 1 and MAIN[weapon.class] and id ~= last_arms then main[#main + 1] = id end
        if weapon.slot == 2 and weapon.class == "pistol" and id ~= last_arms then side[#side + 1] = id end
    end
    local arms = { KNIFE }
    local pistols = #main == 0 or (#side > 0 and math.random() < PISTOL_ROUND)
    if pistols then
        if #side > 0 then arms[2] = pick(side) end
    else
        arms[2] = pick(main)
        arms[3] = allowed({ SIDEARM })[1]
    end
    last_arms = arms[2]
    local kinds = allowed(GRENADES)
    for i = 1, #kinds > 0 and setting("grenades") or 0 do arms[#arms + 1] = kinds[(i - 1) % #kinds + 1] end
    return arms
end

-- ---------- Course of a tournament ----------

local function call(text, second)
    return text .. "|" .. current.first.name .. "|" .. current.second.name .. (second and "|" .. second or "")
end

local function bench_all()
    each(function(player)
        if player:alive() then player:bench() end
    end)
end

local function tell_wait()
    each(function(player)
        local line = ""
        if not player:is_bot() and #rounds > 0 and phase() ~= "result" then
            local entrant = entrant_of(player)
            if not entrant then
                line = "duel.next_time"
            elseif entrant.out then
                line = "duel.out"
            elseif current and (current.first == entrant or current.second == entrant) then
                line = ""
            else
                line = "duel.wait"
            end
        end
        player:hud("duel", line)
    end)
end

-- Bots come at once, while the first player is still loading the map. Nobody should miss the draw because of that.
local function enough_players()
    return #game.players() >= 2 and (anybody_watches() or game.time() - signup_began >= LONGEST_SIGNUP)
end

local function begin_signup()
    entrants, rounds, current, ring = {}, {}, nil, nil
    if phase() ~= "waiting" then signup_began = game.time() end
    match.bracket(nil)
    hide_marks()
    if not enough_players() then
        match.phase("waiting", 0)
    else
        match.phase("duel_signup", first_tournament and setting("duel_signup") or math.min(NEXT_SIGNUP, setting("duel_signup")))
    end
    each(function(player)
        player:set_loadout(nil)
        -- Bots would only waste bullets on each other until it begins.
        if not player:alive() and not player:is_bot() then player:respawn() end
    end)
    tell_wait()
end

local function begin_round()
    game.clear_field()
    swapped = not swapped
    ring.radius = setting("duel_radius")
    show_ring()
    game.marker("first", nil)
    game.marker("second", nil)
    match.phase("duel_ready", setting("duel_ready"))
    local arms = choose_arms()
    for side, entrant in ipairs { current.first, current.second } do
        local player = player_of(entrant)
        player:set_loadout(arms)
        player.data.look_until = nil
        player.data.start = ring.starts[swapped and 3 - side or side]
        player:respawn()
        player:set_frozen(true)
        if arms and arms[2] then player:notice("duel.weapon|" .. game.weapon(arms[2]).name) end
    end
    show_tree(false)
end

local function announce()
    if current.round == #rounds then return "duel.begins_final" end
    if current.round == #rounds - 1 then return "duel.begins_semi" end
    return "duel.begins"
end

local function begin_duel()
    bench_all()
    draws, last_arms = 0, nil
    begin_round()
    game.banner(call(announce()), setting("duel_ready"))
    tell_wait()
end

-- The tree is shown before every duel, also with what was decided without one.
local function show_next()
    if #game.players() < 2 then
        begin_signup()
        return
    end
    match.apply_settings()
    bench_all()
    hide_marks()
    current = next_duel()
    if current then
        match.phase("duel_tree", setting("duel_pause"))
        -- Now, because looking at the whole map takes a moment that would be felt in the round.
        choose_ring()
    else
        match.phase("duel_champion", CHAMPION)
        local best = champion()
        game.banner("duel.champion|" .. best.name, CHAMPION)
        each(function(player) player:sound("assets/sounds/level_up.wav") end)
    end
    show_tree(true)
    tell_wait()
end

local function finish_duel(winner, reason)
    local best = winner == 1 and current.first or current.second
    local other = winner == 1 and current.second or current.first
    decide(current, winner)
    other.out = true
    match.phase("duel_over", DUEL_PAUSE)
    game.banner(reason .. "|" .. best.name .. "|" .. other.name, DUEL_PAUSE)
end

-- winner is 1 or 2, or nothing for a round without one.
local function end_round(winner, reason, killed)
    game.marker("first", nil)
    game.marker("second", nil)
    if not winner then
        draws = draws + 1
        if draws <= DRAWS then
            match.phase("duel_pause", ROUND_PAUSE)
            game.banner("duel.draw", ROUND_PAUSE)
            return
        end
        winner, reason = math.random(2), "duel.luck"
    end
    draws = 0
    local side = winner == 1 and "first_wins" or "second_wins"
    current[side] = current[side] + 1
    if current[side] >= wins_needed(current) then
        finish_duel(winner, current.round == #rounds and "duel.wins_final" or "duel.wins")
        if killed then match.show_last_kill() end
    else
        match.phase("duel_pause", ROUND_PAUSE)
        game.banner(reason .. "|" .. (winner == 1 and current.first or current.second).name, ROUND_PAUSE)
    end
    show_tree(false)
end

local function side_of(player)
    local entrant = current and entrant_of(player)
    if not entrant then return nil end
    return current.first == entrant and 1 or current.second == entrant and 2 or nil
end

-- The time is over: whoever has more health has won the round.
local function compare()
    local a, b = player_of(current.first), player_of(current.second)
    local first, second = a:health() + a:armor() / 1000, b:health() + b:armor() / 1000
    if first == second then
        end_round(nil)
    else
        end_round(first > second and 1 or 2, "duel.round_health")
    end
end

-- ---------- Events ----------

game.on("MatchStart", function()
    match.goal(0)
    places = {}
    if #game.players() > 0 then first_tournament = false end
    begin_signup()
end)

game.on("PhaseEnded", function(event)
    local over = event.phase
    if over == "duel_signup" then
        local now = game.time()
        if now - newest < NEWCOMERS and now - signup_began < math.max(LONGEST_SIGNUP, setting("duel_signup")) then
            match.phase("duel_signup", NEWCOMERS)
            return
        end
        if not enough_players() then
            begin_signup()
            return
        end
        match.apply_settings()
        draw()
        show_next()
    elseif over == "duel_tree" then
        begin_duel()
    elseif over == "duel_ready" then
        began = game.time()
        match.phase("duel", setting("duel_time"))
        for _, entrant in ipairs { current.first, current.second } do
            local player = player_of(entrant)
            player:set_frozen(false)
            player.data.outside = false
        end
        each(function(player) player:sound("assets/sounds/beep.wav") end)
        game.banner("duel.fight", 1)
    elseif over == "duel" then
        compare()
    elseif over == "duel_pause" then
        begin_round()
    elseif over == "duel_over" then
        current = nil
        show_next()
    elseif over == "duel_champion" then
        local best = player_of(champion())
        hide_marks()
        match.finish(best and best.id or 0)
        tell_wait()
    elseif over == "result" then
        match.restart()
    end
end)

game.on("PlayerJoin", function(event)
    local player = event.player
    newest = game.time()
    if phase() == "waiting" then
        if enough_players() then begin_signup() elseif not player:is_bot() then player:respawn() end
    elseif phase() == "duel_signup" then
        if not player:is_bot() then player:respawn() end
    else
        take_place(player)
        if #rounds > 0 then show_tree(phase() == "duel_tree" or phase() == "duel_champion") end
        tell_wait()
    end
end)

game.on("PlayerLeave", function(event)
    local leaving = event.player
    local entrant, side = entrant_of(leaving), side_of(leaving)
    if entrant then entrant.gone = true end
    if #rounds == 0 then return end
    local now = phase()
    -- Somebody may have come first and is still without a place.
    each(function(player)
        if player ~= leaving and not entrant_of(player) and not side then take_place(player) end
    end)
    if side and (now == "duel" or now == "duel_ready" or now == "duel_pause") then
        game.marker("first", nil)
        game.marker("second", nil)
        finish_duel(3 - side, "duel.gave_up")
        show_tree(false)
    elseif side and now == "duel_tree" then
        current = nil
        show_next()
    else
        show_tree(now == "duel_tree" or now == "duel_champion")
    end
    tell_wait()
end)

game.on("PlayerSpawn", function(event)
    local player = event.player
    if player.data.start and phase() == "duel_ready" then
        player:set_position(player.data.start)
        player:face(ring.middle)
    end
end)

game.on("PlayerDamage", function(event)
    if not fighting() then event.cancel = true end
end)

game.on("PlayerDeath", function(event)
    local side = fighting() and side_of(event.victim)
    if side then
        end_round(3 - side, "duel.round", event.killer ~= nil and event.killer ~= event.victim)
    elseif phase() == "waiting" or phase() == "duel_signup" then
        -- Drowned or fallen while waiting.
        local victim = event.victim
        game.after(1, function()
            if (phase() == "waiting" or phase() == "duel_signup") and not victim:alive() then victim:respawn() end
        end)
    end
end)

game.every(STEP, function()
    if phase() == "waiting" and enough_players() then begin_signup() end
    if not fighting() then return end
    shrink()
    local shown = setting("duel_reveal")
    if shown > 0 and game.time() - began >= shown then
        game.marker("first", { player = player_of(current.first), color = FIRST_COLOR, label = current.first.name })
        game.marker("second", { player = player_of(current.second), color = SECOND_COLOR, label = current.second.name })
    end
    for _, entrant in ipairs { current.first, current.second } do
        local player = player_of(entrant)
        local outside = flat_distance(player:position(), ring.middle) > ring.radius
        if outside then
            if not player.data.outside then player:sound("assets/sounds/beep.wav") end
            player:notice("duel.outside")
            player:hurt(math.max(1, math.floor(setting("duel_outside") * STEP + 0.5)))
            -- That can have been the end of the round.
            if not fighting() then return end
        end
        player.data.outside = outside
    end
end)

-- ---------- Bots ----------

local function lead(bot, other)
    local here, there = bot:position(), other:position()
    local far = flat_distance(here, ring.middle)
    local now = game.time()
    if far > ring.radius * 0.9 then
        bot:go_to(ring.middle, { radius = math.max(1, ring.radius * 0.5), hold = true, hurry = far > ring.radius })
    elseif now - began > SEARCH and flat_distance(there, ring.middle) < ring.radius then
        bot:go_to(there, { radius = 1.5, hold = true })
    else
        local data = bot.data
        if not data.look_until or now > data.look_until then
            data.look_until = now + 3
            data.look_at = ring.middle
            for _ = 1, 20 do
                local place = pick(places)
                if flat_distance(place, ring.middle) < ring.radius * 0.7 and math.abs(place.y - ring.middle.y) <= FLAT then
                    data.look_at = place
                    break
                end
            end
        end
        bot:go_to(data.look_at, { radius = 1.5, hold = true })
    end
end

game.every(BOT_STEP, function()
    if not fighting() then
        each(function(bot)
            if bot:is_bot() then bot:go_to(nil) end
        end)
        return
    end
    local first, second = player_of(current.first), player_of(current.second)
    if first:is_bot() then lead(first, second) end
    if second:is_bot() then lead(second, first) end
end)
