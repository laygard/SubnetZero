-- The rule "funny_hits": weapons do little damage, but every hit does something funny to the victim for a while.
-- Works in every mode. The host also sets how much damage is left and how long an effect lasts.
local MOST = 3          -- effects on one player at the same time
local PAUSE = 0.35      -- seconds between two new ones, so that a burst does not bring all of them at once
local CLUCK = 0.9       -- seconds between two sounds of a chicken
local COLOR = "#ff8cf0"

local last = {}         -- by player id: when the last one began
local chickens = {}     -- by player id: true

-- "share" is the part of the time the host has set. The other values are those of player:effect.
local EFFECTS = {
    { name = "slow", icon = "slow", values = { speed = 0.3, jump = 0.7 } },
    { name = "float", icon = "feather", values = { gravity = 0.07 }, lift = 2.6, share = 0.8 },
    { name = "huge", icon = "big", values = { size = 2.1 } },
    { name = "tiny", icon = "small", values = { size = 0.45, speed = 1.15 } },
    { name = "ice", icon = "ice", values = { grip = 0.05 } },
    { name = "hop", icon = "hop", values = { hopping = true, jump = 0.8 } },
    { name = "inverted", icon = "inverted", values = { inverted = true }, share = 0.7 },
    { name = "drunk", icon = "drunk", values = { view = "drunk", spread = 2.5 } },
    { name = "chicken", icon = "voice", values = {}, chicken = true },
    { name = "wobbly", icon = "spread", values = { spread = 9 } },
}

local function active() return match.setting("funny_hits") == 1 end

local function start(victim, attacker, effect)
    local values = { seconds = match.setting("funny_hits_time") * (effect.share or 1), label = "hits." .. effect.name, icon = effect.icon, color = COLOR }
    for key, value in pairs(effect.values) do values[key] = value end
    victim:effect(effect.name, values)
    if effect.lift then
        local speed = victim:velocity()
        victim:set_velocity { x = speed.x, y = math.max(speed.y, effect.lift), z = speed.z }
    end
    if effect.chicken then chickens[victim.id] = true end
    game.sound("assets/sounds/trap_spring.wav", victim:position(), 18)
    if attacker then attacker:notice("hits.did_" .. effect.name .. "|" .. victim:name()) end
end

game.on("PlayerDamage", function(event)
    -- A fall or a script has no weapon.
    if not active() or not event.weapon or not event.attacker then return end
    local victim = event.victim
    event.damage = math.max(1, event.damage * match.setting("funny_hits_damage") / 100)
    if game.time() - (last[victim.id] or -10) < PAUSE then return end

    local free, running = {}, 0
    for _, effect in ipairs(EFFECTS) do
        if victim:effect_left(effect.name) > 0 then
            running = running + 1
        elseif not (effect.name == "huge" and victim:effect_left("tiny") > 0) and not (effect.name == "tiny" and victim:effect_left("huge") > 0) then
            free[#free + 1] = effect
        end
    end
    if running >= MOST or #free == 0 then return end
    last[victim.id] = game.time()
    start(victim, event.attacker.id ~= victim.id and event.attacker or nil, free[math.random(#free)])
end)

game.every(CLUCK, function()
    for id in pairs(chickens) do
        local player = game.player(id)
        if player and player:alive() and player:effect_left("chicken") > 0 then
            local place = player:position()
            game.sound("assets/sounds/chicken_" .. (math.random() < 0.3 and "cackle_" .. math.random(4) or "cluck_" .. math.random(5)) .. ".ogg", { place.x, place.y + 1.5, place.z }, 28)
        else
            chickens[id] = nil
        end
    end
end)
