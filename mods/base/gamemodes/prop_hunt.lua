-- Prop Hunt: one team turns into objects and hides between real ones, the other one searches.
-- The real ones are the decoration of the map. After every round the sides change.

local setting = match.setting
local round = 0
local STEP = 0.25

-- For maps without any decoration of their own.
local USUAL = {
    "base:crate", "base:crate_small", "base:barrel", "base:canister", "base:cone", "base:bucket",
    "base:toolbox", "base:gas_bottle", "base:tires", "base:chair", "base:plant", "base:cable_drum",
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

-- Small objects are hard to hit but do not survive much.
local function health_of(kind)
    local volume = kind.size.x * kind.size.y * kind.size.z
    return math.floor(math.max(25, math.min(150, 30 + volume * 180)))
end

-- ---------- Objects of the map ----------

-- Some objects change their place in every round, so nobody can learn by heart where the real ones are.
local function arrange_objects()
    local pieces = game.decor()
    local types = {}
    for _, piece in ipairs(pieces) do
        table.insert(types, piece.type)
    end
    if #types == 0 then types = USUAL end

    local missing = {}
    local moving = math.floor(#pieces * setting("moved_props") / 100)
    for i = #pieces, 1, -1 do
        -- Mixed on the way, so every piece has the same chance.
        local other = math.random(i)
        pieces[i], pieces[other] = pieces[other], pieces[i]
        -- Nothing may float in the air.
        if #missing < moving and not pieces[i].loaded and game.remove_decor(pieces[i].id) then
            table.insert(missing, pieces[i].type)
        end
    end
    for i = 1, math.floor(setting("props")) - #pieces do
        table.insert(missing, types == USUAL and USUAL[(i - 1) % #USUAL + 1] or types[math.random(#types)])
    end

    for i, place in ipairs(game.places(#missing, 2)) do
        game.add_decor { type = missing[i], position = place, yaw = math.random(360) }
    end
end

local function object_in_view(player, reach, margin)
    local object = game.find_decor(player:eye(), player:look(), reach, margin)
    return object and game.decor_type(object.type)
end

-- ---------- Players ----------

local function become(player, kind, fresh)
    -- The share of the health stays, so changing does not heal.
    local before = player.data.kind
    local share = not fresh and before and player:health() / health_of(before) or 1
    player.data.kind = kind
    player:disguise { model = kind.model, size = kind.size }
    player:set_health(math.max(1, math.floor(health_of(kind) * share + 0.5)))
    player:hud("prop", "hunt.you_are|" .. kind.name .. "|" .. player:health())
end

local function equip(player)
    player:reset_inventory()
    if hides(player) then
        local pieces = game.decor()
        become(player, game.decor_type(#pieces > 0 and pieces[math.random(#pieces)].type or USUAL[1]), true)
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
    -- Also puts all decoration back.
    game.clear_field()
    match.apply_settings()
    round = round + 1
    arrange_objects()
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
    -- Also makes the teams equal, otherwise nobody would ever begin after a whole team has left.
    match.apply_settings()
    if count(function(player) return player:team() == 1 end) > 0 and count(function(player) return player:team() == 2 end) > 0 then
        begin_round()
    elseif phase() ~= "waiting" then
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
    match.show_last_kill()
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
    if phase() ~= "live" or (attacker and attacker ~= event.victim and hides(attacker)) then
        event.cancel = true
    elseif attacker and attacker ~= event.victim then
        attacker.data.wrong = false
    end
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

-- A bullet into a real object costs the seeker health, however many objects it hits. The object suffers as well,
-- so the map can be cleared, but only at a price. Whoever hits a hider with the same bullet pays nothing.
game.on("DecorDamage", function(event)
    local player = event.player
    if phase() ~= "live" or (player and hides(player)) then
        event.cancel = true
    elseif player and event.weapon and player:alive() and not player.data.wrong then
        player.data.wrong = true
        game.after(0, function()
            if player.data.wrong and phase() == "live" and player:alive() then player:hurt(math.floor(setting("wrong_shot"))) end
            player.data.wrong = false
        end)
    end
end)

game.on("UsePressed", function(event)
    local player = event.player
    if not hides(player) or not player:alive() or (phase() ~= "hide" and phase() ~= "live") then return end
    local kind = object_in_view(player, 6, 0.15)
    if kind then become(player, kind, false) else player:notice("hunt.nothing") end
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
        if kind then player:hud("prop", "hunt.you_are|" .. kind.name .. "|" .. player:health()) end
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
