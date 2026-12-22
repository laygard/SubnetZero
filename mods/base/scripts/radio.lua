-- Short messages to the own team, chosen with two keys and a digit.
local MENUS = {
    { key = "X", title = "radio.orders", lines = { "radio.go_a", "radio.go_b", "radio.follow", "radio.hold", "radio.back", "radio.cover" } },
    { key = "C", title = "radio.reports", lines = { "radio.yes", "radio.no", "radio.enemy", "radio.help", "radio.clear", "radio.thanks" } },
}
local PAUSE = 1.5

if match.teams() == 2 then
    for number, menu in ipairs(MENUS) do
        local action = game.action("radio" .. number, menu.title, menu.key)
        game.on("ActionPressed", function(event)
            local sender = event.player
            if event.action ~= action or not sender:alive() then return end
            sender:menu(menu.title, menu.lines, function(item)
                if not sender:alive() or game.time() < (sender.data.radio_ready or 0) then return end
                sender.data.radio_ready = game.time() + PAUSE
                for _, player in ipairs(game.players()) do
                    if player:team() == sender:team() then
                        player:message("radio.line|" .. sender:name() .. "|" .. menu.lines[item])
                        player:sound("assets/sounds/radio.wav", 0.6)
                    end
                end
            end)
        end)
    end
end
