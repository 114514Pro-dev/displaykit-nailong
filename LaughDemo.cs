using System.IO;
using System.Collections.Generic;
using VoiceChat.Codec;
using VoiceChat.Codec.Enums;
using VoiceChat.Networking;
using SpeakerToy = LabApi.Features.Wrappers.SpeakerToy;
using System;
using DisplayKit.Elements;
using DisplayKit.Enums;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Loader.Features.Plugins;
using Mirror;
using PlayerRoles;
using UnityEngine;
using UnityEngine.UIElements;
using Logger = LabApi.Features.Console.Logger;

public sealed partial class LaughDemo : Plugin
{
    public override string Name => "Laugh Demo";
    public override string Description => "Single-viewer offline DisplayKit demonstration";
    public override string Author => "Lab";
    public override Version Version => new(1,0,0);
    public override Version RequiredApiVersion => new(LabApi.Features.LabApiProperties.CompiledVersion);
    readonly List<DisplayCanvas> layers = new();
    const byte AudioId = 172;
    const int Samples = 960;
    readonly float[] frame = new float[Samples];
    readonly byte[] packet = new byte[500];
    readonly byte[] tiles = Read("tiles.bin"), pcm = Read("laugh.pcm");
    SpeakerToy speaker;
    OpusEncoder encoder;
    int offset, audioFrame;
    float reveal;
    bool closed;

    static byte[] Read(string file)
    {
        using var stream = typeof(LaughDemo).Assembly.GetManifestResourceStream("LaughDemo." + file);
        using var reader = new BinaryReader(stream);
        return reader.ReadBytes((int)stream.Length);
    }
    void ClearMedia()
    {
        foreach (var layer in layers) layer.Destroy();
        layers.Clear();
        encoder?.Dispose();
        encoder = null;
        speaker?.Destroy();
        speaker = null;
        closed = true;
    }
    ReferenceHub viewer;
    float start, sample;
    int connection, opacity;

    LiteNetLib.NetPeer peer;
    bool savedStats;
    long total, sent;


    public override void Enable()
    {
        PlayerEvents.ChangedRole += Role;
        PlayerEvents.Left += Left;
        StaticUnityMethods.OnUpdate += Tick;
    }
    public override void Disable()
    {
        PlayerEvents.ChangedRole -= Role;
        PlayerEvents.Left -= Left;
        StaticUnityMethods.OnUpdate -= Tick;
        Stop();
    }
    void Stop()
    {
        if (peer != null) peer.NetManager.EnableStatistics = savedStats;
        peer = null;
        ClearMedia();
        viewer = null;

    }
    void Left(PlayerLeftEventArgs e) { if (viewer == e.Player.ReferenceHub) Stop(); }
    void Role(PlayerChangedRoleEventArgs e)
    {
        if (viewer == e.Player.ReferenceHub) Stop();
        if (viewer != null || e.NewRole.RoleTypeId != RoleTypeId.ClassD || e.Player.IsNpc) return;
        viewer = e.Player.ReferenceHub;
        connection = viewer.connectionToClient.connectionId;
        start = sample = Time.realtimeSinceStartup;
        opacity = -1;
        closed = false;
        offset = audioFrame = 0;
        reveal = 0;
        foreach (var remote in Mirror.LiteNetLib4Mirror.LiteNetLib4MirrorServer.Peers.Values)
        {
            peer = remote;
            savedStats = peer.NetManager.EnableStatistics;
            peer.NetManager.EnableStatistics = true;
            total = peer.NetManager.Statistics.BytesSent;
            sent = peer.Statistics.BytesSent;
            break;
        }
    }
    void Tick()
    {
        if (viewer == null) return;
        float now = Time.realtimeSinceStartup, t = now - start;
        if (peer != null && now - sample >= 1)
        {
            long server = peer.NetManager.Statistics.BytesSent, client = peer.Statistics.BytesSent;
            float dt = now-sample;
            Logger.Info($"Laugh demo t={t:F2} dt={dt:F2} server={(server-total)/dt/1024:F2} viewer={connection} rate={(client-sent)/dt/1024:F2} KiB/s");
            sample = now;
            total = server;
            sent = client;
        }
        if (closed)
        {
            if (now-reveal>5.6f) Stop();
            return;
        }
        // Spread construction over the native role intro. No per-tile updates during playback.
        if (offset < tiles.Length)
        {
            if (t >= 2.5f + layers.Count*0.44f) BuildLayer();
            return;
        }
        if (t > 21) { Stop(); return; }
        if (speaker == null)
        {
            speaker = SpeakerToy.Create(viewer.transform.position, networkSpawn:false);
            speaker.ControllerId = AudioId;
            speaker.IsSpatial = false;
            speaker.IsStatic = true;
            speaker.MinDistance = 0f;
            speaker.MaxDistance = 10000f;
            speaker.Volume = 0.85f;
            speaker.Spawn();
            encoder = new OpusEncoder(OpusApplicationType.Audio);
        }
        if (reveal == 0)
        {
            if (t < 9.2f) return;
            foreach (var layer in layers)
                if (!layer.Observers.TryGetValue(connection, out var status) || status != ObserverStatus.Constructed)
                    return;
            reveal = now;
            Logger.Info($"Laugh ready t={t:F2} layers={layers.Count} tiles={offset/11}");
        }
        float elapsed = now-reveal;
        if (elapsed >= 4.35f) { ClearMedia(); return; }
        // Reveal every tile in the same update. Only the white field fades.
        int level = Mathf.RoundToInt(10*Mathf.Clamp01(Mathf.Min(elapsed,4.35f-elapsed)/0.18f));
        if (level != opacity)
        {
            layers[0].Display.Opacity = level/10f;
            if ((level == 10) != (opacity == 10))
                for (int i=1;i<layers.Count;i++) layers[i].Display.Opacity = level==10 ? 1 : 0;
            opacity = level;
        }
        while (audioFrame*Samples*2 < pcm.Length && elapsed >= 0.08f+audioFrame*0.02f)
        {
            int pos = audioFrame++*Samples*2;
            for (int i=0;i<Samples;i++,pos+=2)
                frame[i] = pos<pcm.Length ? BitConverter.ToInt16(pcm,pos)/32768f : 0;
            int len = encoder.Encode(frame,packet,Samples);
            if (len > 2 && len <= 500) viewer.connectionToClient.Send(new AudioMessage(AudioId,packet,len));
        }
    }
    void BuildLayer()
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
        canvas.Spawn(viewer);
    }
}



