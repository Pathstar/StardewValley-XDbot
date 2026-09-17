using StardewModdingAPI;
﻿using Microsoft.Xna.Framework;

namespace XDBot;

public class Config
{
    // public SButton DebugKey { get; set; }

    public bool isLocal { get; set; }
    public string ip { get; set; }
    public int port { get; set; }
    public string clientName { get; set; }
    public string commandTrigge { get; set; }
    public bool debugMode { get; set; }

    public Config()
    {
        commandTrigge = "@xd";
        isLocal = false;
        ip = "127.0.0.1";
        port = 9000;
        clientName = "STARDEW";
        debugMode = true;
    }
}