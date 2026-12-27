using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Communications;
using Fika.Core.Main.Utils;
using Fika.Core.Modding;
using Fika.Core.Modding.Events;
using Fika.Core.Networking;
using Fika.Core.Networking.LiteNetLib;
using UIFixes.Net;

namespace UIFixes.Fika;

public static class Sync
{
    private static readonly Dictionary<ConfigEntryBase, string> OriginalSettings = [];

    private static bool ConfigReceived;

    private static readonly string Version = typeof(Plugin).Assembly.GetName().Version.ToString(3);

    public static void Init()
    {
        Plugin.Instance.Log.LogInfo("Fika detected, initializing settings sync");

        // Calling new Action() myself is required. Otherwise the compiler will generate a static class to cache the action, and that class
        // is walked by tarkov at load, forcing a fika dll load, which pukes when fika is missing!
        FikaEventDispatcher.SubscribeEvent(new Action<FikaNetworkManagerCreatedEvent>(OnFikaNetworkManagerCreated));
        FikaEventDispatcher.SubscribeEvent(new Action<PeerConnectedEvent>(OnPeerConnected));
        FikaEventDispatcher.SubscribeEvent(new Action<FikaRaidStartedEvent>(OnRaidStarted));
        FikaEventDispatcher.SubscribeEvent(new Action<FikaGameEndedEvent>(OnGameEnded));
    }

    private static void OnPeerConnected(PeerConnectedEvent ev)
    {
        if (!FikaBackendUtils.IsServer)
        {
            return;
        }

        var settings = Settings.SyncedConfigs().Select(configEntry => configEntry.GetSerializedValue());
        ConfigPacket packet = new(Version, [.. settings]);

        Plugin.Instance.Log.LogInfo($"Peer connected; sending Fika sync packet to peer {ev.Peer.Id}");
        Singleton<FikaServer>.Instance.SendDataToPeer(ref packet, DeliveryMethod.ReliableUnordered, ev.Peer);
    }

    private static void OnFikaNetworkManagerCreated(FikaNetworkManagerCreatedEvent ev)
    {
        switch (ev.Manager)
        {
            case FikaServer server:
                // Manual call to new EventHandler() required, see comment above about new Action.
                Plugin.Instance.Config.SettingChanged += new EventHandler<SettingChangedEventArgs>(OnServerSettingChanged);
                break;
            case FikaClient client:
                client.RegisterPacket(new Action<ConfigPacket>(HandlePacketClient));
                break;
        }
    }

    private static void OnServerSettingChanged(object sender, SettingChangedEventArgs args)
    {
        if (!args.ChangedSetting.IsSynced())
        {
            return;
        }

        var settings = Settings.SyncedConfigs().Select(configEntry => configEntry.GetSerializedValue());
        ConfigPacket packet = new(Version, [.. settings]);

        Plugin.Instance.Log.LogInfo("Synced setting changed; sending Fika sync packet to all peers");
        Singleton<FikaServer>.Instance.SendData(ref packet, DeliveryMethod.ReliableUnordered);
    }

    private static void OnRaidStarted(FikaRaidStartedEvent ev)
    {
        if (!ev.IsServer && !ConfigReceived)
        {
            Plugin.Instance.Log.LogError("Fika sync config not received! UI Fixes missing from host?");
            NotificationManager.DisplayWarningNotification("UI Fixes sync failed! UI Fixes is required on host", ENotificationDurationType.Long);
        }
    }

    private static void OnGameEnded(FikaGameEndedEvent ev)
    {
        if (ev.ExitStatus == ExitStatus.Transit)
        {
            return;
        }

        if (ev.IsServer)
        {
            Plugin.Instance.Config.SettingChanged -= new EventHandler<SettingChangedEventArgs>(OnServerSettingChanged);
        }
        else
        {
            foreach (var (config, originalValue) in OriginalSettings)
            {
                config.SetReadonly(false);
                config.SetSerializedValue(originalValue);
            }

            OriginalSettings.Clear();

            ConfigReceived = false;
        }
    }

    private static void HandlePacketClient(ConfigPacket packet)
    {
        Plugin.Instance.Log.LogInfo("Fika sync config received");
        ConfigReceived = true;

        if (packet.Version != Version)
        {
            Plugin.Instance.Log.LogError($"UIFixes version mismatch: your client has {Version}, host has {packet.Version}");
            NotificationManager.DisplayWarningNotification($"UIFixes version mismatch! You: {Version}, Host: {packet.Version}", ENotificationDurationType.Long);
            return;
        }

        foreach (var (config, value) in Settings.SyncedConfigs().Zip(packet.Settings, (key, value) => (key, value)))
        {
            if (!OriginalSettings.ContainsKey(config))
            {
                OriginalSettings[config] = config.GetSerializedValue();
            }

            config.SetSerializedValue(value);
            config.SetReadonly(true, "Set by Fika host");
        }

        NotificationManager.DisplayMessageNotification("UIFixes configuration synced from host");
    }
}