-- Gun Game: every kill gives the next weapon. The last kill needs the knife.
-- The number of kills is the progress, so it survives a lost connection by itself.

local KNIFE = "base:knife"

-- From easy to difficult. Weapons that the host does not allow are left out.
local ORDER = {
    "base:pistol_standard", "base:pistol_burst", "base:pistol_dual", "base:pistol_revolver",
    "base:smg_cheap", "base:smg_compact", "base:smg_fast",
    "base:shotgun_sawed", "base:shotgun_pump",
    "base:rifle_budget", "base:rifle_burst", "base:rifle_allround", "base:rifle_heavy",
    "base:mg_light", "base:mg_medium",
    "base:sniper_light", "base:sniper_auto", "base:sniper_heavy",
    "base:machete",
}

-- With all weapons these come in addition, each kind after its relatives above.
local MORE = {
    pistol = { "base:pistol_silenced", "base:pistol_auto" },
    smg = { "base:smg_silenced", "base:smg_large", "base:smg_piercing" },
    shotgun = { "base:shotgun_semi", "base:shotgun_auto" },
    rifle = { "base:rifle_budget_b", "base:rifle_silenced", "base:rifle_scoped", "base:rifle_heavy_scoped" },
    machinegun = { "base:mg_heavy" },
    sniper = { "base:sniper_lever", "base:sniper_auto_b" },
    melee = { "base:flamethrower", "base:grenade_launcher", "base:crossbow", "base:taser", "base:axe", "base:crowbar" },
}

local ladder = {}

local function all_ids()
    local ids = {}
    local all = match.setting("all_weapons") >= 1
    for i, id in ipairs(ORDER) do
        local class = game.weapon(id).class
        local following = ORDER[i + 1] and game.weapon(ORDER[i + 1]).class
        if class == "melee" then
            -- What a mod brings for fun comes shortly before the end.
            for _, other in ipairs(game.weapons()) do
                local weapon = game.weapon(other)
                -- Nobody would ever get on with something that hardly hurts.
                if weapon.party and not weapon.harmless then table.insert(ids, other) end
            end
        end
        if all and class == "melee" then
            for _, other in ipairs(MORE.melee) do table.insert(ids, other) end
        end
        table.insert(ids, id)
        if all and class ~= "melee" and following ~= class then
            for _, other in ipairs(MORE[class] or {}) do table.insert(ids, other) end
        end
    end
    return ids
end

local function per_level() return math.floor(match.setting("level_kills")) end

local function goal() return #ladder * per_level() end

local function build_ladder()
    local order = math.floor(match.setting("weapon_order"))
    ladder = {}
    for _, id in ipairs(all_ids()) do
        local weapon = game.weapon(id)
        if weapon and not weapon.banned then
            table.insert(ladder, order == 1 and 1 or #ladder + 1, id)
        end
    end
    if order == 2 then
        for i = #ladder, 2, -1 do
            local other = math.random(i)
            ladder[i], ladder[other] = ladder[other], ladder[i]
        end
    end
    table.insert(ladder, KNIFE)
end

local function level(kills) return math.min(math.floor(kills / per_level()) + 1, #ladder) end

local function show(player)
    local now = level(player:kills())
    local following = ladder[now + 1]
    player:hud("level", "gungame.level|" .. now .. "|" .. #ladder .. "|" .. game.weapon(ladder[now]).name)
    player:hud("next", following and "gungame.next|" .. game.weapon(following).name or "gungame.final")
end

local function equip(player)
    local id = ladder[level(player:kills())]
    player:reset_inventory()
    if id ~= KNIFE then player:give(id) end
    show(player)
end

-- A team is as far as its best player.
local function update_teams()
    if match.teams() ~= 2 then return end
    local best = { 0, 0 }
    for _, player in ipairs(game.players()) do
        local team = player:team()
        if best[team] then best[team] = math.max(best[team], player:kills()) end
    end
    for team = 1, 2 do match.add_team_score(team, best[team] - match.team_score(team)) end
end

local function finish()
    local winner, best = 0, 0
    if match.teams() == 2 then
        local blue, red = match.team_score(1), match.team_score(2)
        winner = blue > red and 1 or red > blue and 2 or 0
    else
        for _, player in ipairs(game.players()) do
            local kills = player:kills()
            if kills > best then
                best, winner = kills, player.id
            elseif kills == best then
                winner = 0
            end
        end
    end
    match.finish(winner)
end

local function advance(player, before)
    local kills = player:kills()
    if kills >= goal() then
        match.finish(match.teams() == 2 and player:team() or player.id)
    elseif level(kills) > level(before) then
        if level(kills) == #ladder then
            game.banner("gungame.last|" .. player:name(), 3)
        end
        player:sound("assets/sounds/level_up.wav")
        if player:alive() then equip(player) else show(player) end
    else
        show(player)
    end
end

game.on("MatchStart", function()
    build_ladder()
    match.goal(goal())
    match.phase("running", match.setting("round_minutes") * 60)
end)

game.on("PlayerJoin", function(event)
    if event.returned then return end
    -- Whoever comes later starts next to the last one, not at the very beginning.
    local lowest
    for _, player in ipairs(game.players()) do
        if player ~= event.player and (not lowest or player:kills() < lowest) then lowest = player:kills() end
    end
    if lowest and lowest > 0 then event.player:add_kills(lowest - event.player:kills()) end
end)

game.on("PlayerSpawn", function(event) equip(event.player) end)

game.on("PlayerDeath", function(event)
    local killer, victim = event.killer, event.victim
    if match.current_phase() ~= "running" or not killer or killer == victim then return end
    if match.teams() == 2 and killer:team() == victim:team() then return end

    local before = killer:kills() - 1
    if level(before) == #ladder and event.weapon ~= KNIFE then
        -- Only the knife counts at the end.
        killer:add_kills(-1)
        return
    end

    if event.weapon == KNIFE and match.setting("knife_steals") >= 1 and level(victim:kills()) > 1 then
        -- Back to the start of the weapon before.
        victim:add_kills((level(victim:kills()) - 2) * per_level() - victim:kills())
        victim:notice("gungame.stolen|" .. killer:name())
        victim:sound("assets/sounds/level_down.wav")
        show(victim)
    end

    advance(killer, before)
    update_teams()
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then finish() else match.restart() end
end)
