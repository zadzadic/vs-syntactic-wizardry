using ProtoBuf;
namespace SyntacticWizardry.Game;
[ProtoContract] public sealed class Request { [ProtoMember(1)] public string Action {get;set;}=""; [ProtoMember(2)] public string SpellJson {get;set;}=""; [ProtoMember(3)] public long Revision {get;set;} [ProtoMember(4)] public int[] ResearchPosition {get;set;}=Array.Empty<int>(); [ProtoMember(5)] public int[] DeskPosition {get;set;}=Array.Empty<int>(); }
[ProtoContract] public sealed class State { [ProtoMember(1)] public string SpellJson {get;set;}=""; [ProtoMember(2)] public float Mana {get;set;} [ProtoMember(3)] public float MaxMana {get;set;} [ProtoMember(4)] public string Message {get;set;}=""; [ProtoMember(5)] public long Revision {get;set;} [ProtoMember(6)] public bool Scribe {get;set;} [ProtoMember(7)] public bool Research {get;set;} }

[ProtoContract] public sealed class AreaOutline { [ProtoMember(1)] public int[] Voxels {get;set;}=Array.Empty<int>(); [ProtoMember(2)] public int LifetimeMs {get;set;}=4000; }
