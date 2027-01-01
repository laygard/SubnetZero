-- The rule "watcher": whoever dies first becomes the Watcher and annoys those who still live, until the round is over.
-- Where everybody comes back after a few seconds, the Watcher stays out for a while and then the next one who dies takes over.
-- Nobody is picked twice before all others had their turn.
local STARTS = 3          -- seconds until the first effect
local PAUSE = 6           -- seconds between two effects
local BOT_THINKS = 4      -- up to so many seconds more for a bot
local ENOUGH = 3          -- players, where everybody comes back. With two the other one would be alone
local MOST_ITEMS = 9      -- of a menu
local COLOR = "#a06bff"
-- Everybody starts again after these, or the living cannot do anything.
local QUIET = { result = true, round_end = true, waiting = true, starting = true, buy = true, wave_lost = true, duel_signup = true, duel_champion = true }

-- "share" is the part of the time the host has set. The values are those of player:effect. "body" does not fit to a disguise.
local EFFECTS = {
    { name = "tiny", icon = "small", body = true, values = { size = 0.4, speed = 1.1 } },
    { name = "huge", icon = "big", body = true, values = { size = 2.1 } },
    { name = "slow", icon = "slow", values = { speed = 0.35, jump = 0.7 } },
    { name = "fast", icon = "speed", values = { speed = 2.4, grip = 0.5 } },
    { name = "one_shot", icon = "bullet", values = { single_shot = true } },
    { name = "inverted", icon = "inverted", share = 0.7, values = { inverted = true } },
    { name = "hop", icon = "hop", values = { hopping = true, jump = 0.8 } },
    { name = "drunk", icon = "drunk", values = { view = "drunk", spread = 2.5 } },
    { name = "hen", icon = "chicken", body = true, share = 0.7, values = {
        speed = 1.4, jump = 1.25, gravity = 0.6, unarmed = true,
        form = { model = "assets/props/chicken_white.glb", scale = 1.3, size = { 0.42, 0.57, 0.42 } },
    } },
}

local ACTION = game.action("watcher", "watcher.action", "K")
local watcher = nil       -- id, ready (when the next effect is possible)
local last_watcher = nil
local had_turn = {}       -- by player id: true
local last_victim = nil

local function active() return match.setting("watcher") == 1 end

local function current() return watcher and game.player(watcher.id) end

-- ---------- Whom and what ----------

local function living(player)
    local list, everybody = {}, match.teams() ~= 2 or match.setting("friendly_fire") == 1
    for _, other in ipairs(game.players()) do
        if other.id ~= player.id and other:alive() and (everybody or other:team() ~= player:team()) then list[#list + 1] = other end
    end
    return list
end

--- Those whose turn it is. When all had theirs it begins again, but not with the last one.
local function victims(player)
    local all = living(player)
    local function waiting()
        local list = {}
        for _, other in ipairs(all) do
            if not had_turn[other.id] then list[#list + 1] = other end
        end
        return list
    end
    local list = waiting()
    if #list == 0 and #all > 0 then
        for _, other in ipairs(all) do had_turn[other.id] = #all > 1 and other.id == last_victim or nil end
        list = waiting()
    end
    return list
end

local function effects_for(victim)
    local list = {}
    for _, effect in ipairs(EFFECTS) do
        -- With one round per magazine for everybody nobody would notice that one.
        if not (effect.body and victim:disguised()) and not (effect.name == "one_shot" and match.setting("reloading") == 2) then list[#list + 1] = effect end
    end
    return list
end

local function annoy(player, victim, effect)
    local values = { seconds = match.setting("watcher_effect_time") * (effect.share or 1), label = "watcher." .. effect.name, icon = effect.icon, color = COLOR }
    for key, value in pairs(effect.values) do values[key] = value end
    -- Always the same name: a new one takes the place of the old one.
    victim:effect("watcher", values)
    victim:notice("watcher.got_" .. effect.name)
    game.sound("assets/sounds/trap_spring.wav", victim:position(), 18)
    player:notice("watcher.did_" .. effect.name .. "|" .. victim:name())
    had_turn[victim.id] = true
    last_victim = victim.id
    watcher.ready = game.time() + PAUSE
end

-- ---------- Who ----------

local function show(player)
    local wait = math.ceil(watcher.ready - game.time())
    player:hud("watcher", wait > 0 and "watcher.wait|" .. wait or "watcher.ready")
end

local function stop()
    local player = current()
    watcher = nil
    if player then player:hud("watcher", "") end
end

local function may_follow(victim)
    if watcher then
        local player = current()
        -- People have more fun with it than bots.
        if player and (victim:is_bot() or not player:is_bot()) then return false end
    end
    -- In waves of bots they die all the time.
    if victim:is_bot() and match.current_phase() == "wave" then return false end
    -- Not the same one twice in a row, unless there is only one person.
    if victim.id == last_watcher then
        for _, other in ipairs(game.players()) do
            if other.id ~= victim.id and (victim:is_bot() or not other:is_bot()) then return false end
        end
    end
    return #living(victim) > 0
end

game.on("PlayerDeath", function(event)
    local victim = event.victim
    if not active() or QUIET[match.current_phase()] or not may_follow(victim) then return end
    local before, seconds = current(), match.setting("watcher_time")
    local comes_back = match.setting("respawns") == 1
    if comes_back and #game.players() < ENOUGH then return end
    stop()
    if before then before:hold_respawn(0) end
    if comes_back then victim:hold_respawn(seconds) end
    watcher = { id = victim.id, ready = game.time() + STARTS + (victim:is_bot() and math.random() * BOT_THINKS or 0) }
    last_watcher = victim.id
    victim:notice("watcher.you")
    show(victim)
    -- Where roles are secret nobody may hear who is dead.
    if match.setting("secret") == 0 then
        for _, player in ipairs(game.players()) do
            if player.id ~= victim.id then player:message("watcher.is|" .. victim:name()) end
        end
    end
end)

game.on("PlayerSpawn", function(event)
    if watcher and watcher.id == event.player.id then stop() end
end)

game.on("PlayerLeave", function(event)
    had_turn[event.player.id] = nil
    if watcher and watcher.id == event.player.id then watcher = nil end
end)

game.on("PhaseChanged", function(event)
    if QUIET[event.phase] then stop() end
end)

game.on("MatchStart", function()
    stop()
    had_turn, last_watcher, last_victim = {}, nil, nil
end)

-- ---------- What the Watcher does ----------

--- Whether this player may do something right now. Says why not.
local function is_ready(player)
    if not watcher or watcher.id ~= player.id then return false end
    local wait = math.ceil(watcher.ready - game.time())
    if wait > 0 then player:notice("watcher.wait|" .. wait) end
    return wait <= 0
end

local function choose_effect(player, id)
    local victim = game.player(id)
    if not victim then return end
    local effects, names = effects_for(victim), {}
    for i, effect in ipairs(effects) do names[i] = "watcher." .. effect.name end
    player:menu("watcher.what|" .. victim:name(), names, function(item)
        if not is_ready(player) then return end
        -- A lot can happen while somebody thinks.
        local chosen = game.player(id)
        local possible = false
        for _, other in ipairs(victims(player)) do possible = possible or other.id == id end
        if not chosen or not possible or (effects[item].body and chosen:disguised()) then return player:notice("watcher.too_late") end
        annoy(player, chosen, effects[item])
    end)
end

game.on("ActionPressed", function(event)
    local player = event.player
    if event.action ~= ACTION or not is_ready(player) then return end
    local list = victims(player)
    if #list == 0 then return player:notice("watcher.nobody") end
    local ids, names = {}, { "watcher.anybody" }
    while #list > 0 and #names < MOST_ITEMS do
        local other = table.remove(list, #list + #names > MOST_ITEMS and math.random(#list) or 1)
        ids[#ids + 1] = other.id
        names[#names + 1] = other:name()
    end
    player:menu("watcher.whom", names, function(item)
        choose_effect(player, ids[item == 1 and math.random(#ids) or item - 1])
    end)
end)

game.every(0.5, function()
    local player = current()
    if not player then return end
    if not active() then
        stop()
        player:hold_respawn(0)
    elseif not player:is_bot() then
        show(player)
    elseif game.time() >= watcher.ready then
        local list = victims(player)
        if #list == 0 then return end
        local victim = list[math.random(#list)]
        local effects = effects_for(victim)
        annoy(player, victim, effects[math.random(#effects)])
        watcher.ready = watcher.ready + math.random() * BOT_THINKS
    end
end)
