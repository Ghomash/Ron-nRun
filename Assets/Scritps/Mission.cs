using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[CreateAssetMenu(fileName = "Missions", menuName = "FingerDriver/Mission", order = 0)]
[System.Serializable]
public class MissionObject : ScriptableObject
{
    [HideInInspector] public int passedMisstionIndex;
    [HideInInspector] public int activeMisstionIndex;
    public Mission[] missions;

}
[System.Serializable]
public class Mission
{
    private bool _done = false;
    private bool _skip = false;

    [SerializeField] private MissionType _missionType;
    [SerializeField,Range(0,5)] private int _roandCount=0;
    [SerializeField,Range(1,5)] private int _timesCount=1;
    [SerializeField] private int _value;
    [SerializeField,Space(5)] private MissionGiftType _giftType;
    [SerializeField] private int _giftValue;

    public bool done => _done;
    public bool skip => _skip;

    public MissionType missionType=> _missionType;
    public int roandCount=>_roandCount;
    public int timesCount => _timesCount;
    public int value=>_value;

    public MissionGiftType missionGiftType=> _giftType;
    public int giftValue => _giftValue;

   public Mission Clone()
    {
        return MemberwiseClone() as Mission;
    }
    public string ToString()
    {

        switch (_missionType)
        {
            case MissionType.Distance:
                return ((_timesCount>0)?_timesCount+" times,":"")+((_roandCount>0)?_roandCount+" round":"")+"to move "+_value+"m";
                break;
            case MissionType.Fule:
                break;
            case MissionType.Coin:
                break;
            case MissionType.Drift:
                break;
            case MissionType.Perfect:
                break;
            case MissionType.DestroyObject:
                break;
        }



        return "";

    }
}
public enum MissionType
{
    Distance,Fule,Coin,Drift,Perfect,DestroyObject
}
public enum MissionGiftType
{
    Coin,Gem,Car
}