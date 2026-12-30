-- King of the Hill: whoever is alone in the marked circle collects points for the team.
--
-- Works on every map. Zones with the name "hill" say where the hill can be, their middle counts.
-- Without them the game looks for open places that are about equally far for both teams.

local STEP = 0.1
local MOST_HILLS = 5         -- places on a map without zones of its own
local APART = 22             -- wished meters between them
local BELOW, ABOVE = 1.2, 2.6 -- how much lower or higher somebody may be and still counts
local SOUND_PAUSE = 4
local DRY_TIME = 45          -- seconds a new hill should stay above rising water

local COLORS = { free = "#e8edf0", contested = "#ffd23f", [1] = "team_1", [2] = "team_2" }

local setting = match.setting
local hills = {}      -- all places
local order = {}      -- those that are still to come, the next one last
local hill = nil      -- where it is now
local upcoming = nil  -- where it goes, once that has been announced
local moves_at = 0
local holder = nil    -- team number, "contested" or nil
local held = 0        -- seconds since the last point
local last_sound = -100

local function moving() return setting("hill_moves") > 0 and #hills > 1 end
local function running() return match.current_phase() == "running" end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function flat_distance(a, b)
    local x, z = a.x - b.x, a.z - b.z
    return math.sqrt(x * x + z * z)
end

-- ---------- Places ----------

local function find_hills()
    hills = {}
    for _, zone in ipairs(game.zones("hill")) do
        -- The zone may hang in the air, the ring lies on the ground.
        hills[#hills + 1] = game.raycast(zone.position, { 0, -1, 0 }, 30).position
    end
    if #hills == 0 then hills = game.fair_places(MOST_HILLS, APART, setting("hill_radius")) end
    if #hills == 0 then hills = game.places(1, 0) end
end

-- Where water rises, a hill has to stay dry for a while.
local function floods(place, seconds)
    local water = game.water_level(seconds)
    return water ~= nil and place.y < water
end

-- Every place comes once before one of them comes again, and never twice in a row.
local function draw_hill()
    if #order == 0 then
        for i = 1, #hills do order[i] = hills[i] end
        for i = #order, 2, -1 do
            local other = math.random(i)
            order[i], order[other] = order[other], order[i]
        end
        if #order > 1 and order[#order] == hill then
            order[1], order[#order] = order[#order], order[1]
        end
    end
    return table.remove(order)
end

local function next_hill()
    local place = draw_hill()
    for _ = 1, 2 * #hills do
        if not floods(place, DRY_TIME) then return place end
        place = draw_hill()
    end
    -- The highest one is the last to go under.
    for _, other in ipairs(hills) do
        if other.y > place.y then place = other end
    end
    return place
end

-- ---------- Display ----------

local function show()
    local status = "hill.free"
    if holder == "contested" then status = "hill.contested" elseif holder then status = "hill.held_" .. holder end
    game.marker("hill", {
        position = hill, radius = setting("hill_radius"), color = COLORS[holder or "free"], label = "hill.name", status = status,
    })
end

local function set_holder(new)
    if new == holder then return end
    holder = new
    held = 0
    show()
    if type(new) ~= "number" or game.time() - last_sound < SOUND_PAUSE then return end
    last_sound = game.time()
    each(function(player)
        player:sound(player:team() == new and "assets/sounds/level_up.wav" or "assets/sounds/level_down.wav", 0.7)
    end)
end

local function announce()
    upcoming = next_hill()
    game.marker("next", { position = upcoming, color = "#b8c4cb", label = "hill.next" })
    game.banner("hill.moves_soon|" .. math.ceil(moves_at - game.time()), 3)
    game.sound("assets/sounds/radio.wav", upcoming, 300)
end

local function move()
    hill = upcoming or next_hill()
    upcoming = nil
    moves_at = game.time() + setting("hill_move_time")
    holder = nil
    held = 0
    game.marker("next", nil)
    show()
    game.banner("hill.moved", 3)
    game.sound("assets/sounds/beep.wav", hill, 300)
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

-- A place of its own for every bot, the same one as long as the hill does not move.
local function post(bot, place, role, from, to)
    local data = bot.data
    if data.post_hill ~= place or data.post_role ~= role then
        local angle, way = math.random() * 2 * math.pi, from + math.random() * (to - from)
        data.post_hill, data.post_role = place, role
        data.post = { x = place.x + math.cos(angle) * way, y = place.y, z = place.z + math.sin(angle) * way }
    end
    return data.post
end

-- Most of a team go into the circle. While the team holds it, every third one keeps watch around it,
-- and leaves for the next place as soon as that is known.
local function direct_bots()
    local radius = setting("hill_radius")
    local number = { 0, 0 }
    each(function(player)
        local team = player:team()
        if not player:is_bot() or not player:alive() or not number[team] then return end
        number[team] = number[team] + 1
        local guards = number[team] % 3 == 0
        if guards and upcoming then
            player:go_to(post(player, upcoming, "next", 0, radius * 0.6), { radius = 1.5, hold = true })
        elseif guards and holder == team then
            player:go_to(post(player, hill, "guard", radius, radius + 5), { radius = 2, hold = true })
        else
            player:go_to(post(player, hill, "hold", 0, radius * 0.6), { radius = 1, hold = true })
        end
    end)
end

-- ---------- Match ----------

local function finish()
    local first, second = match.team_score(1), match.team_score(2)
    match.finish(first == second and 0 or first > second and 1 or 2)
end

local function occupant()
    local inside, players = { 0, 0 }, { 0, 0 }
    local radius = setting("hill_radius")
    each(function(player)
        local team = player:team()
        if not players[team] then return end
        players[team] = players[team] + 1
        if player:alive() then
            local position = player:position()
            local height = position.y - hill.y
            if flat_distance(position, hill) <= radius and height > -BELOW and height < ABOVE then inside[team] = inside[team] + 1 end
        end
    end)
    local both = players[1] > 0 and players[2] > 0
    if inside[1] > 0 and inside[2] > 0 then return "contested", both end
    return inside[1] > 0 and 1 or inside[2] > 0 and 2 or nil, both
end

-- Fixed sides on maps that have them. Everywhere else the game keeps the teams apart.
local function set_side(player)
    player:set_spawn_group(player:team() == 2 and "attack" or "defend")
end

game.on("MatchStart", function()
    match.goal(setting("hill_points"))
    find_hills()
    order = {}
    -- The first one is the fairest of all.
    hill = hills[1]
    if floods(hill, DRY_TIME) then hill = next_hill() end
    for i = #hills, 2, -1 do
        local place = math.random(#order + 1)
        table.insert(order, place, hills[i])
    end
    upcoming, holder, held = nil, nil, 0
    moves_at = game.time() + setting("hill_move_time")
    each(function(player)
        set_side(player)
        player:set_money(0)
    end)
    show()
    match.phase("running", setting("hill_minutes") * 60)
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then finish() elseif event.phase == "result" then match.restart() end
end)

game.every(STEP, function()
    if not running() or not hill then return end
    each(set_side)
    local now = game.time()
    if moving() then
        if upcoming and floods(upcoming, 0) then upcoming = nil end
        if floods(hill, 0) then moves_at = now end
        if now >= moves_at then
            move()
        elseif not upcoming and setting("hill_warning") > 0 and moves_at - now <= setting("hill_warning") then
            announce()
        end
    end

    local team, both = occupant()
    set_holder(team)
    -- Alone on the server nobody should win by standing around.
    if type(team) ~= "number" or not both then return end
    held = held + STEP
    if held >= 1 - STEP / 2 then
        held = held - 1
        match.add_team_score(team, setting("hill_rate"))
        if match.team_score(team) >= setting("hill_points") then finish() end
    end
end)

game.every(0.5, function()
    if running() and hill then direct_bots() end
end)

-- ---------- Money, only with the shop ----------

local function add_money(player, amount)
    player:set_money(math.max(0, math.min(player:money() + amount, setting("max_money"))))
end

game.on("PlayerJoin", function(event) set_side(event.player) end)
game.on("TeamChanged", function(event) set_side(event.player) end)

game.on("PlayerSpawn", function(event)
    if setting("shop") == 0 then return end
    local player = event.player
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
    if setting("shop") == 0 or not killer or killer == victim then return end
    if killer:team() == victim:team() then return add_money(killer, -setting("kill_money")) end
    local info = event.weapon and game.weapon(event.weapon)
    add_money(killer, info and info.kill_reward or setting("kill_money"))
end)
