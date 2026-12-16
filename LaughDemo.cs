using System;
using System.Collections.Generic;
using System.IO;
using CustomPlayerEffects;
using DisplayKit.Elements;
using DisplayKit.Enums;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Loader.Features.Plugins;
using PlayerRoles;
using UnityEngine;
using UnityEngine.UIElements;
using VoiceChat.Codec;
using VoiceChat.Codec.Enums;
using VoiceChat.Networking;
using Player = LabApi.Features.Wrappers.Player;
using SpeakerToy = LabApi.Features.Wrappers.SpeakerToy;
using Logger = LabApi.Features.Console.Logger;

public sealed class LaughDemo : Plugin
{
    public override string Name => "Nailong Flash";
    public override string Description => "DisplayKit reaction for flashed players and their spectators";
    public override string Author => "Lab";
    public override Version Version => new(1,1,0);
    public override Version RequiredApiVersion => new(LabApi.Features.LabApiProperties.CompiledVersion);

    readonly Dictionary<Player,View> views = new();
    readonly Queue<View> pending = new();
    readonly byte[] tiles = Read("tiles.bin"), pcm = Read("laugh.pcm");
    SpeakerToy speaker;
    float nextScan, nextLayer;
    readonly bool measure = Environment.GetEnvironmentVariable("NAILONG_STATS") == "1";
    LiteNetLib.LiteNetManager manager;
    bool savedStats;
    float sampleTime;
    long serverBytes;
    readonly Dictionary<int,long> previous = new();

    void Sample(float now)
    {
        var peers = Mirror.LiteNetLib4Mirror.LiteNetLib4MirrorServer.Peers;
        if (manager == null)
        {
            foreach (var peer in peers.Values)
            {
                manager = peer.NetManager;
                savedStats = manager.EnableStatistics;
                manager.EnableStatistics = true;
                serverBytes = manager.Statistics.BytesSent;
                sampleTime = now;
                break;
            }
            foreach (var pair in peers) previous[pair.Key] = pair.Value.Statistics.BytesSent;
            return;
        }
        float dt = now - sampleTime;
        if (dt < 1) return;
        long total = manager.Statistics.BytesSent;
        foreach (var pair in peers)
        {
            long sent = pair.Value.Statistics.BytesSent;
            if (previous.TryGetValue(pair.Key,out long last))
                Logger.Info($"Nailong t={now:F2} dt={dt:F2} server={(total-serverBytes)/dt/1024:F2} peer={pair.Key} rate={(sent-last)/dt/1024:F2} KiB/s");
            previous[pair.Key] = sent;
        }
        serverBytes = total;
        sampleTime = now;
    }
    const int Samples = 960;

    static byte[] Read(string file)
    {
        using var stream = typeof(LaughDemo).Assembly.GetManifestResourceStream("LaughDemo." + file);
        using var reader = new BinaryReader(stream);
        return reader.ReadBytes((int)stream.Length);
    }

    public override void Enable()
    {
        PlayerEvents.Left += Left;
        ServerEvents.WaitingForPlayers += Reset;
        StaticUnityMethods.OnUpdate += Tick;
    }
    public override void Disable()
    {
        StaticUnityMethods.OnUpdate -= Tick;
        ServerEvents.WaitingForPlayers -= Reset;
        PlayerEvents.Left -= Left;
        Reset();
    }
    void Reset()
    {
        if (manager != null) manager.EnableStatistics = savedStats;
        manager = null;
        previous.Clear();
        pending.Clear();
        foreach (var view in views.Values) view.Dispose();
        views.Clear();
        ReleaseSpeaker();
        nextScan = nextLayer = 0;
    }
    void ReleaseSpeaker()
    {
        if (speaker != null && !speaker.IsDestroyed) speaker.Destroy();
        speaker = null;
    }
    void Left(PlayerLeftEventArgs e)
    {
        if (views.TryGetValue(e.Player,out var view))
        {
            views.Remove(e.Player);
            view.Dispose();
        }
        if (views.Count == 0) Reset();
    }

    // One non-spatial speaker, with Opus packets addressed to each viewer separately.
    void PrepareSpeaker(Player viewer)
    {
        var used = new HashSet<byte>();
        foreach (var other in SpeakerToy.List) used.Add(other.ControllerId);
        int id = 1;
        while (id <= byte.MaxValue && used.Contains((byte)id)) id++;
        if (id > byte.MaxValue) return;
        speaker = SpeakerToy.Create(viewer.ReferenceHub.transform.position,networkSpawn:false);
        speaker.ControllerId = (byte)id;
        speaker.IsSpatial = false;
        speaker.IsStatic = true;
        speaker.MinDistance = 0;
        speaker.MaxDistance = 10000;
        speaker.Volume = 0.85f;
        speaker.Spawn();
    }
    void Tick()
    {
        float now = Time.realtimeSinceStartup;
        if (measure) Sample(now);
        if (now >= nextScan)
        {
            nextScan = now + 0.5f;
            foreach (var p in Player.ReadyList)
            {
                if (p.ConnectionToClient == null || !p.IsPlayer || views.ContainsKey(p)) continue;
                var view = new View(p);
                views.Add(p,view);
                pending.Enqueue(view);
            }
        }
        // Round-robin construction limits simultaneous joins to one layer per server interval.
        if (pending.Count > 0 && now >= nextLayer)
        {
            var v = pending.Dequeue();
            if (!v.Disposed)
            {
                if (now >= v.NextBuild)
                {
                    v.BuildLayer(tiles);
                    v.NextBuild = now + 0.44f;
                    nextLayer = now + 0.06f;
                }
                if (v.offset < tiles.Length) pending.Enqueue(v);
            }
        }
        foreach (var pair in views)
        {
            var p = pair.Key;
            var view = pair.Value;
            if (p.ConnectionToClient == null || view.offset < tiles.Length || !view.Ready()) continue;
            if (speaker == null || speaker.IsDestroyed) PrepareSpeaker(p);
            var target = p.Role == RoleTypeId.Spectator ? p.CurrentlySpectating : p;
            if (measure && view.Observed != target)
            {
                view.Observed = target;
                Logger.Info($"Nailong observer={p.PlayerId} watching={target?.PlayerId} role={p.Role}");
            }
            bool active = target != null && target.IsAlive && target.TryGetEffect<Flashed>(out var flash) && flash.IsEnabled;
            view.Update(active ? target : null, now, speaker, pcm);
        }
    }

    sealed class View : IDisposable
    {
        readonly Player viewer;
        readonly List<DisplayCanvas> layers = new();
        readonly float[] frame = new float[Samples];
        readonly byte[] packet = new byte[500];
        public int offset;
        public float NextBuild;
        public bool Disposed { get; private set; }
        bool ready;
        Player subject;
        public Player Observed;
        OpusEncoder encoder;
        int audioFrame;
        float start;
        public View(Player player) => viewer = player;
        public bool Ready()
        {
            if (ready) return true;
            foreach (var layer in layers)
                if (!layer.Observers.TryGetValue(viewer.ConnectionToClient.connectionId,out var status)
                    || status != ObserverStatus.Constructed) return false;
            ready = true;
            Logger.Info($"Nailong ready viewer={viewer.PlayerId}");
            return true;
        }
        public void Dispose()
        {
            Disposed = true;
            encoder?.Dispose();
            foreach (var layer in layers) layer.Destroy();
            layers.Clear();
        }
        public void Update(Player target,float now,SpeakerToy speaker,byte[] pcm)
        {
            if (target != subject)
            {
                subject = target;
                foreach (var layer in layers) layer.Display.Opacity = target == null ? 0 : 1;
                encoder?.Dispose();
                encoder = null;
                audioFrame = 0;
                start = now;
                if (Environment.GetEnvironmentVariable("NAILONG_STATS") == "1") Logger.Info($"Nailong viewer={viewer.PlayerId} subject={target?.PlayerId} t={now:F2}");
                if (target != null && speaker != null) encoder = new OpusEncoder(OpusApplicationType.Audio);
            }
            if (encoder == null || speaker == null) return;
            while (audioFrame*Samples*2 < pcm.Length && now-start >= audioFrame*0.02f)
            {
                int pos = audioFrame++*Samples*2;
                for (int i=0;i<Samples;i++,pos+=2)
                    frame[i] = pos<pcm.Length ? BitConverter.ToInt16(pcm,pos)/32768f : 0;
                int len = encoder.Encode(frame,packet,Samples);
                if (len > 2 && len <= packet.Length)
                    viewer.ConnectionToClient.Send(new AudioMessage(speaker.ControllerId,packet,len));
            }
            if (audioFrame*Samples*2 >= pcm.Length)
            {
                encoder.Dispose();
                encoder = null;
            }
        }
        public void BuildLayer(byte[] tiles)
        {
            var canvas = DisplayCanvas.Create();
            canvas.SortOrder = 310 + layers.Count;
            canvas.Flex.Grow = 1;
            canvas.Display.Opacity = 0;
            if (layers.Count==0) canvas.Background.Color = Color.white;
            else
            {
                var pin = canvas.AddElement();
                pin.Position.Position = Position.Absolute;
                pin.Position.Left = Length.Percent(50);
                pin.Position.Top = Length.Percent(50);
                pin.Size.Width = 0;
                pin.Size.Height = 0;
                for (int i=0;i<330 && offset<tiles.Length;i++,offset+=11)
                {
                    var b = pin.AddElement();
                    b.Position.Position = Position.Absolute;
                    b.Position.Left = BitConverter.ToInt16(tiles,offset);
                    b.Position.Top = BitConverter.ToInt16(tiles,offset+2);
                    b.Size.Width = BitConverter.ToInt16(tiles,offset+4);
                    b.Size.Height = BitConverter.ToInt16(tiles,offset+6);
                    b.Background.Color = (Color)new Color32(tiles[offset+8],tiles[offset+9],tiles[offset+10],255);
                }
            }
            layers.Add(canvas);
            canvas.Spawn(viewer.ReferenceHub);
        }
    }
}
