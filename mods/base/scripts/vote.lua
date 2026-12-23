-- Votes about the next map, a restart or a player. More than half of all real players have to agree.
local SECONDS, PAUSE = 20, 30

local action = game.action("vote", "vote.title", "N")
local vote = nil
local ready_at = 0

local function people()
    local list = {}
    for _, player in ipairs(game.players()) do
        if not player:is_bot() then list[#list + 1] = player end
    end
    return list
end

local function tell(text)
    for _, player in ipairs(people()) do player:message(text) end
end

local function finish()
    local current = vote
    vote = nil
    ready_at = game.time() + PAUSE
    local passed = current.yes > #people() / 2
    tell((passed and "vote.passed|" or "vote.failed|") .. current.yes .. "|" .. current.no)
    if passed then current.action() end
end

local function start(sender, text, what)
    if vote then return sender:notice("vote.running") end
    if game.time() < ready_at then return sender:notice("vote.wait") end
    local current = { yes = 0, no = 0, action = what }
    vote = current
    tell(text)
    local function count(name)
        if vote ~= current then return end
        current[name] = current[name] + 1
        local half = #people() / 2
        if current.yes > half or current.no >= half then finish() end
    end
    for _, player in ipairs(people()) do
        if player ~= sender then
            player:menu(text, { "vote.yes", "vote.no" }, function(item) count(item == 1 and "yes" or "no") end)
        end
    end
    game.after(SECONDS, function()
        if vote == current then finish() end
    end)
    count("yes")
end

local function choose_map(sender)
    local maps, names = match.maps(), {}
    for i, map in ipairs(maps) do names[i] = map.name end
    sender:menu("vote.map", names, function(item)
        start(sender, "vote.ask_map|" .. sender:name() .. "|" .. maps[item].name, function() match.next_map(maps[item].id) end)
    end)
end

local function choose_player(sender)
    local others, names = {}, {}
    for _, player in ipairs(people()) do
        if player ~= sender then
            others[#others + 1] = player.id
            names[#names + 1] = player:name()
        end
    end
    if #others == 0 then return end
    sender:menu("vote.kick", names, function(item)
        start(sender, "vote.ask_kick|" .. sender:name() .. "|" .. names[item], function()
            local player = game.player(others[item])
            if player then player:kick() end
        end)
    end)
end

game.on("ActionPressed", function(event)
    if event.action ~= action then return end
    local sender = event.player
    sender:menu("vote.title", { "vote.map", "vote.restart", "vote.kick" }, function(item)
        if item == 1 then
            choose_map(sender)
        elseif item == 2 then
            start(sender, "vote.ask_restart|" .. sender:name(), match.restart)
        else
            choose_player(sender)
        end
    end)
end)
