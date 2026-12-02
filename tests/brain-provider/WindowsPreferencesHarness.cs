using System.Runtime.Serialization;

namespace CapriDesktop
{
    [DataContract]
    internal sealed partial class Preferences
    {
        [DataMember] public int Tier;
        [DataMember] public bool Tiered;
        [DataMember] public bool NoAi;
        [DataMember] public string BrainProvider;
        [DataMember] public string ProviderModel;
        [DataMember] public bool ProviderOn;
        [DataMember] public string LocalModel;
        [DataMember] public int BrainPort;
        [DataMember] public string BrainAddress;
        [DataMember] public string NvidiaKey;
        [DataMember] public string NvidiaModel;
        [DataMember] public string PaidKey;
        [DataMember] public string PaidModel;
        [DataMember] public string PaidPlan;
        [DataMember] public string PlanModel;
        [DataMember] public bool PlanPicked;
        [DataMember] public string TextKey;
        [DataMember] public string TextModel;
        [DataMember] public string ServerKey;
        [DataMember] public string AsideKey;
        [DataMember] public string VoiceKey;
    }
}
