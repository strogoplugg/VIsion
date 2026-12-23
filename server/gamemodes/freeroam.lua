-- VISION Online — Freeroam Gamemode (Lua 5.4)
-- Commands:
--   /help                  - list available commands
--   /veh [model_id]        - spawn a vehicle next to you (default: 411)
--   /tp <x> <y> <z>        - teleport to coordinates
--   /tp <preset>           - teleport to preset (center, airport, harbor)

local TELEPORT_PRESETS = {
    center  = { x = 0.0,    y = 0.0,    z = 2.0 },
    airport = { x = 1200.0, y = -850.0, z = 5.0 },
    harbor  = { x = -450.0, y = 620.0,  z = 3.0 },
}

function on_player_join(player_id, player_name)
    server.log("Freeroam: player joined: " .. player_name .. " (#" .. tostring(player_id) .. ")")
    server.send_chat(player_id, "Welcome to VISION Online Freeroam, " .. player_name .. "! Type /help for commands.", "Freeroam")
    server.send_chat(0, player_name .. " joined the server.", "System")
end

function on_player_leave(player_id, player_name, reason)
    server.log("Freeroam: player left: " .. player_name .. " (" .. reason .. ")")
    server.send_chat(0, player_name .. " left the server (" .. reason .. ").", "System")
end

function on_player_chat(player_id, player_name, text)
    if string.sub(text, 1, 1) ~= "/" then
        return false -- normal chat message
    end

    local args = {}
    for word in string.gmatch(text, "%S+") do
        table.insert(args, word)
    end
    local cmd = string.lower(args[1] or "")

    if cmd == "/help" then
        server.send_chat(player_id, "Commands: /veh [model_id], /tp <x> <y> <z> | /tp <center|airport|harbor>", "Freeroam")
        return true
    end

    if cmd == "/veh" then
        local model_id = tonumber(args[2]) or 411
        local px, py, pz = server.get_player_pos(player_id)
        if not px then
            px, py, pz = 0.0, 0.0, 1.0
        end
        server.spawn_vehicle(model_id, px + 4.0, py, pz + 0.5, player_id)
        server.send_chat(player_id, "Spawned vehicle model #" .. tostring(model_id) .. " nearby!", "Freeroam")
        return true
    end

    if cmd == "/tp" then
        local preset_name = string.lower(args[2] or "")
        local preset = TELEPORT_PRESETS[preset_name]
        if preset then
            server.teleport(player_id, preset.x, preset.y, preset.z)
            server.send_chat(player_id, "Teleported to " .. preset_name .. ".", "Freeroam")
            return true
        end

        local x = tonumber(args[2])
        local y = tonumber(args[3])
        local z = tonumber(args[4])
        if x and y and z then
            server.teleport(player_id, x, y, z)
            server.send_chat(player_id, string.format("Teleported to (%.1f, %.1f, %.1f).", x, y, z), "Freeroam")
            return true
        end

        server.send_chat(player_id, "Usage: /tp <x> <y> <z> or /tp <center|airport|harbor>", "Freeroam")
        return true
    end

    server.send_chat(player_id, "Unknown command: " .. cmd .. " (try /help)", "Freeroam")
    return true
end
