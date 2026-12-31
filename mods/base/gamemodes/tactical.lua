-- Tactical mode: attackers place a charge at one of two sites or eliminate everybody, defenders prevent that.
-- The core only knows phases, teams, money, zones and items. Everything about the charge is written here.
--
-- A map needs starting points with the groups "attack" and "defend" and the zones
-- "site_a", "site_b", "buy_attack" and "buy_defend".

local CHARGE = "base:charge"
local KIT = "base:defuse_kit"
local STEP = 0.1

local setting = match.setting
local attackers = 1
local round = 0
local losses = { 0, 0 }
local charge = nil       -- the object on the ground or at the site
local planted_at = nil   -- its position once it is armed
local work = nil         -- who is placing or defusing, and how far
local shop_closes = 0
local next_beep = 0

local function other(team) return 3 - team end
local function side(player) return player:team() == attackers and "attack" or "defend" end
local function phase() return match.current_phase() end

local function each(action)
    for _, player in ipairs(game.players()) do action(player) end
end

local function count(team, alive_only)
    local number = 0
    each(function(player)
        if player:team() == team and (player:alive() or not alive_only) then number = number + 1 end
    end)
    return number
end

local function add_money(player, amount)
    player:set_money(math.max(0, math.min(player:money() + amount, setting("max_money"))))
end

-- ---------- Shop ----------

local function update_shop(player)
    local open = phase() == "waiting" or phase() == "buy"
        or ((phase() == "live" or phase() == "planted") and game.time() < shop_closes and player.data.in_buy_zone)
    player:set_shop(open and player:alive())
end

local function buy_zone(event, inside)
    if event.zone == "buy_" .. side(event.player) then
        event.player.data.in_buy_zone = inside
        update_shop(event.player)
    end
end

game.on("BuyRequest", function(event)
    if event.id == KIT and event.player:team() == attackers then
        event.cancel = true
        event.player:notice("shop.wrong_team")
    end
end)

-- ---------- Charge ----------

local function remove_charge()
    if charge and charge:exists() then charge:remove() end
    charge = nil
    planted_at = nil
    each(function(player)
        player:take_item(CHARGE)
        player:hud("charge", "")
    end)
end

local function carry(player)
    if charge and charge:exists() then charge:remove() end
    charge = nil
    player:give_item(CHARGE)
    player:hud("charge", "tactical.carry")
end

local function put_down(player, position)
    player:take_item(CHARGE)
    player:hud("charge", "")
    position.y = position.y + 0.8
    charge = game.spawn({
        position = position, size = { 0.34, 0.2, 0.34 }, model = "assets/props/charge.glb", color = "#8a6d3b", gravity = 1, lifetime = 3600,
    })
    each(function(one)
        if one:team() == attackers then one:message("tactical.dropped") end
    end)
end

game.on("EntityTouched", function(event)
    local player = event.player
    if planted_at or not player or not charge or not event.entity or event.entity.id ~= charge.id then return end
    if player:team() == attackers and player:alive() then
        carry(player)
        player:notice("tactical.picked_up")
    end
end)

-- ---------- Bots ----------

local bots = {}

-- What bots buy: the first line for which there is enough money and which is lucky enough.
local WISHES = {
    { money = 5700, chance = 0.2, "base:sniper_heavy", "base:sniper_auto", "base:sniper_auto_b", "base:mg_medium", "base:mg_heavy" },
    { money = 3350, chance = 1, "base:rifle_heavy", "base:rifle_allround", "base:rifle_allround", "base:rifle_burst", "base:rifle_silenced", "base:rifle_scoped", "base:rifle_heavy_scoped", "base:mg_light" },
    { money = 2700, chance = 0.6, "base:rifle_budget", "base:rifle_budget_b", "base:rifle_burst", "base:sniper_light", "base:sniper_lever" },
    { money = 1900, chance = 0.65, "base:smg_compact", "base:smg_compact", "base:smg_cheap", "base:shotgun_pump", "base:shotgun_sawed", "base:shotgun_semi", "base:shotgun_auto", "base:smg_fast", "base:smg_silenced", "base:smg_large", "base:smg_piercing" },
    { money = 1000, chance = 0.3, "base:pistol_revolver", "base:pistol_burst", "base:pistol_dual", "base:pistol_auto" },
}

-- Rich teams buy rifles and armor, poor ones save or take something small.
function bots.shop(player)
    local function try(id) return player:buy(id) end
    local money = player:money()
    -- Now and then somebody goes first with a shield and a good pistol.
    if money >= 2400 and math.random() < 0.08 and try("base:shield") then
        try("base:pistol_revolver")
        money = 0
    end
    for _, wish in ipairs(WISHES) do
        if money >= wish.money and math.random() < wish.chance then
            -- Some weapons belong to the other side, then the next one has to do.
            local first = math.random(#wish)
            for i = 0, #wish - 1 do
                if try(wish[(first + i - 1) % #wish + 1]) then break end
            end
            break
        end
    end
    if player:money() >= 1000 then try("base:vest_helmet") elseif player:money() >= 650 and money > 1500 then try("base:vest") end
    if player:team() ~= attackers and player:money() >= 400 and math.random(2) == 1 then try(KIT) end
    -- Fire instead of an explosion, not on top of it. It comes from a bottle on one side and from a grenade on the other.
    if player:money() >= 600 and math.random(10) <= 3 then
        if not try("base:grenade_molotov") then try("base:grenade_fire") end
    elseif player:money() >= 300 and math.random(2) == 1 then
        try("base:grenade_frag")
    end
    if player:money() >= 200 and math.random(2) == 1 then try("base:grenade_flash") end
end

function bots.near(position, spread)
    return { x = position.x + (math.random() * 2 - 1) * spread, y = position.y, z = position.z + (math.random() * 2 - 1) * spread }
end

-- At the start of a round everybody gets a target. Attackers go together, defenders split up.
function bots.plan()
    local sites = { game.zone("site_a"), game.zone("site_b") }
    if not sites[1] or not sites[2] then return end
    bots.site = sites[math.random(2)]
    local number = 0
    each(function(player)
        if not player:is_bot() then return end
        number = number + 1
        local site = player:team() == attackers and bots.site or sites[number % 2 + 1]
        player.data.post = bots.near(site.position, player:team() == attackers and 6 or 9)
        -- Not all in the same moment, as with real players.
        game.after(0.5 + math.random() * 4, function()
            if player:alive() and phase() == "buy" then bots.shop(player) end
        end)
    end)
end

local function flat_distance(a, b)
    local x, z = a.x - b.x, a.z - b.z
    return math.sqrt(x * x + z * z)
end

-- Repeated often, because the situation changes with every death.
function bots.direct()
    if not bots.site then return end
    local closest, best = nil, math.huge
    if charge and charge:exists() then
        local position = charge:position()
        each(function(player)
            local wanted = planted_at and other(attackers) or attackers
            if player:is_bot() and player:alive() and player:team() == wanted then
                local distance = flat_distance(player:position(), position)
                if distance < best then closest, best = player, distance end
            end
        end)
    end

    each(function(player)
        if not player:is_bot() or not player:alive() then return end
        if player == closest then
            -- Defuse it, or pick it up again.
            player:go_to(charge:position(), { radius = planted_at and 1.2 or 0.3, use = planted_at ~= nil })
        elseif player:has_item(CHARGE) then
            player:go_to(bots.site.position, { radius = 2.5, use = true })
        elseif planted_at then
            player.data.guard = player.data.guard or bots.near(planted_at, 7)
            player:go_to(player.data.guard, { radius = 2 })
        elseif player.data.post then
            player:go_to(player.data.post, { radius = 2.5 })
        end
    end)
end

game.every(0.5, function()
    if phase() == "live" or phase() == "planted" then bots.direct() end
end)

-- ---------- Rounds ----------

local function reset_work()
    if work then
        local player = game.player(work.id)
        if player then
            player:set_movement({ speed = 1, jump = 1 })
            player:hud("work", "")
        end
        work = nil
    end
end

local function prepare(player)
    player:set_frozen(true)
    player.data.in_buy_zone = true
    update_shop(player)
end

local function start_round(fresh)
    round = round + 1
    match.apply_settings()
    match.goal(setting("win_rounds"))
    match.attackers(attackers)
    reset_work()
    remove_charge()
    game.clear_field()
    match.phase("buy", setting("buy_time"))
    local candidates = {}
    each(function(player)
        player:set_spawn_group(side(player))
        if player:alive() and not fresh then
            player:relocate()
            player:refill()
        else
            player:respawn()
        end
        prepare(player)
        if setting("unlimited_money") > 0 then player:set_money(setting("max_money")) end
        player:notice(side(player) == "attack" and "tactical.you_attack" or "tactical.you_defend")
        if player:team() == attackers then candidates[#candidates + 1] = player end
    end)
    if #candidates > 0 then carry(candidates[math.random(#candidates)]) end
    each(function(player) player.data.guard = nil end)
    bots.plan()
end

local function start_half()
    losses = { 0, 0 }
    each(function(player) player:set_money(setting("start_money")) end)
    start_round(true)
end

local function wait_for_players()
    -- Also makes the teams equal, otherwise nobody would ever begin after a whole team has left.
    match.apply_settings()
    reset_work()
    remove_charge()
    round = 0
    attackers = 1
    match.attackers(attackers)
    match.phase("waiting", 0)
    each(function(player)
        player:go_to(nil)
        player:set_money(setting("max_money"))
        player:set_spawn_group(side(player))
        if not player:alive() then player:respawn() end
        player:set_frozen(false)
        update_shop(player)
    end)
end

local function end_round(winner, reason)
    if phase() ~= "live" and phase() ~= "planted" then return end
    reset_work()
    local loser = other(winner)
    losses[winner] = 0
    losses[loser] = losses[loser] + 1
    local consolation = math.min(setting("loss_money") + setting("loss_bonus") * (losses[loser] - 1), setting("max_loss_money"))
    each(function(player)
        if player:team() == winner then add_money(player, setting("win_money"))
        elseif player:team() == loser then add_money(player, consolation) end
        player:set_shop(false)
    end)
    match.add_team_score(winner, 1)
    game.banner("tactical.win_" .. (winner == attackers and "attack" or "defend") .. "|tactical." .. reason, setting("end_time"))
    game.sound(winner == attackers and "assets/sounds/round_attack.wav" or "assets/sounds/round_defend.wav", { 0, 0, 0 }, 300)
    match.phase("round_end", setting("end_time"))
    match.show_last_kill()
end

local function check()
    if phase() == "waiting" then
        if count(1) > 0 and count(2) > 0 then
            match.phase("starting", 3)
            game.banner("tactical.starting", 3)
        end
        return
    end

    if count(1) == 0 or count(2) == 0 then
        if phase() ~= "result" then wait_for_players() end
        return
    end

    if phase() ~= "live" and phase() ~= "planted" then return end
    if count(other(attackers), true) == 0 then
        end_round(attackers, "eliminated")
    elseif phase() == "live" and count(attackers, true) == 0 then
        end_round(other(attackers), "eliminated")
    end
end

game.on("MatchStart", function()
    match.goal(setting("win_rounds"))
    wait_for_players()
end)

game.on("PhaseEnded", function(event)
    if event.phase == "starting" then
        start_half()
    elseif event.phase == "buy" then
        match.phase("live", setting("round_time"))
        shop_closes = game.time() + setting("buy_after")
        each(function(player)
            player:set_frozen(false)
            update_shop(player)
        end)
        game.after(setting("buy_after") + STEP, function() each(update_shop) end)
    elseif event.phase == "live" then
        end_round(other(attackers), "time_over")
    elseif event.phase == "planted" then
        local position = planted_at
        remove_charge()
        game.explode({ position = position, radius = 20, damage = 420 })
        end_round(attackers, "exploded")
    elseif event.phase == "round_end" then
        for team = 1, 2 do
            if match.team_score(team) >= setting("win_rounds") then return match.finish(team) end
        end
        if round == setting("half_rounds") then
            attackers = other(attackers)
            game.banner("tactical.half", 4)
            start_half()
        else
            start_round(false)
        end
    elseif event.phase == "result" then
        match.restart()
    end
end)

game.on("PlayerJoin", function(event)
    local player = event.player
    if not event.returned then player:set_money(setting("start_money")) end
    player:set_spawn_group(side(player))
    if phase() == "waiting" then
        player:set_money(setting("max_money"))
        player:respawn()
        update_shop(player)
    elseif phase() == "buy" then
        player:respawn()
        prepare(player)
    end
    check()
end)

game.on("PlayerLeave", function(event)
    if event.player:has_item(CHARGE) then put_down(event.player, event.player:position()) end
end)

game.on("PlayerDeath", function(event)
    local victim, killer = event.victim, event.killer
    if victim:has_item(CHARGE) then put_down(victim, victim:position()) end
    if killer and killer ~= victim then
        if killer:team() == victim:team() then
            add_money(killer, -setting("kill_money"))
        else
            local info = event.weapon and game.weapon(event.weapon)
            add_money(killer, info and info.kill_reward or setting("kill_money"))
        end
    end
end)

-- While waiting for the other team, everybody can try things out.
game.every(2, function()
    if phase() ~= "waiting" then return end
    each(function(player)
        if not player:alive() then
            player:set_spawn_group(side(player))
            player:respawn()
            update_shop(player)
        end
    end)
end)

-- ---------- Placing and defusing ----------

local function distance(a, b)
    local x, y, z = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(x * x + y * y + z * z)
end

local function can_work(player)
    if not player:alive() or not player:using() or not player:on_ground() then return nil end
    if phase() == "live" and player:has_item(CHARGE) and player.data.site then
        return "plant", setting("plant_time")
    end
    if phase() == "planted" and player:team() ~= attackers and distance(player:position(), planted_at) < 1.6 then
        return "defuse", player:has_item(KIT) and setting("defuse_time_kit") or setting("defuse_time")
    end
end

local function plant(player)
    planted_at = player:position()
    player:take_item(CHARGE)
    player:hud("charge", "")
    charge = game.spawn({
        position = { x = planted_at.x, y = planted_at.y + 0.11, z = planted_at.z }, size = { 0.34, 0.2, 0.34 },
        model = "assets/props/charge.glb", color = "#8a6d3b", lifetime = 3600,
    })
    add_money(player, setting("objective_money"))
    match.phase("planted", setting("explode_time"))
    game.banner("tactical.planted_" .. player.data.site, 4)
    next_beep = game.time()
end

local function bar(share)
    local filled = math.floor(share * 20 + 0.5)
    return "[" .. string.rep("#", filled) .. string.rep("-", 20 - filled) .. "]"
end

game.every(STEP, function()
    check()
    -- Only one at a time. Whoever starts first keeps going.
    local player = work and game.player(work.id)
    local kind, needed
    if player then kind, needed = can_work(player) end
    if work and kind ~= work.kind then reset_work() end
    if not work then
        for _, candidate in ipairs(game.players()) do
            kind, needed = can_work(candidate)
            if kind then
                player = candidate
                work = { id = candidate.id, kind = kind, done = 0 }
                player:set_movement({ speed = 0, jump = 0 })
                game.sound("assets/sounds/work.wav", player:position(), 18)
                break
            end
        end
    end

    if work then
        work.done = work.done + STEP
        player:hud("work", "tactical." .. work.kind .. "|" .. bar(math.min(1, work.done / needed)))
        if work.done >= needed then
            kind = work.kind
            reset_work()
            if kind == "plant" then
                plant(player)
            else
                add_money(player, setting("objective_money"))
                remove_charge()
                end_round(other(attackers), "defused")
            end
        end
    end

    if phase() == "planted" and game.time() >= next_beep then
        game.sound("assets/sounds/beep.wav", planted_at, 45)
        next_beep = game.time() + 1
    end
end)

game.on("ZoneEntered", function(event)
    local site = event.zone:match("^site_(%a)$")
    if site then
        event.player.data.site = site
        if event.player:has_item(CHARGE) then event.player:hud("site", "tactical.can_plant") end
    end
    buy_zone(event, true)
end)

game.on("ZoneLeft", function(event)
    if event.zone:match("^site_") then
        event.player.data.site = nil
        event.player:hud("site", "")
    end
    buy_zone(event, false)
end)
