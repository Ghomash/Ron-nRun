using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[System.Serializable]
public class CarData
{
    public const float
       MaxMovementSpeed = 20,
       MaxMovemetAcceleration = 8000,
       MaxRotationSpeed = 500,
       MaxFuelConsumption = .2f,
       MaxRPM = 1;

    [SerializeField]
    private bool isUnlock = false;

    [SerializeField, Range(-1, 1000)]
    private int priceCoin = 100;

    [SerializeField, Range(-1, 50)]
    private int priceGem = 5;

    [SerializeField, Range(-1, 5)]
    private int priceVideo = -1;

    [SerializeField, Space(10)]
    private Sprite carSprite;

    [SerializeField]
    private Sprite steeringWheelSprite;

    [SerializeField, Range(.5f, 5),Space(10)]
    private float mass = 2;

    [SerializeField, Range(0, MaxRPM)]
    private float maxRpm = .25f;

    [SerializeField, Range(0, MaxMovementSpeed)]
    private float movementMaxSpeed = 15;

    [SerializeField, Range(0, MaxMovemetAcceleration)]
    private float movemetAcceleration = 2500;

    [SerializeField, Range(0, MaxMovementSpeed)]
    private float movementStartSpeed = 8;

    [SerializeField, Range(0, MaxRotationSpeed)]
    private float rotationMaxSpeed = 220;

    [SerializeField, Range(0, MaxFuelConsumption)]
    private float fuelConsumption = .1f;

    ///*fix name;
    public bool IsUnlock { get => isUnlock; set => isUnlock = value; }
    public int PriceCoin => priceCoin;
    public int PriceGem => priceGem;
    public int PriceVideo => PriceVideo;
    public Sprite CarSprite  => carSprite;
    public Sprite SteeringWheelSprite => steeringWheelSprite;
    public float Mass  => mass;
    public float MaxRpm => maxRpm;
    public float MovementMaxSpeed  => movementMaxSpeed; 
    public float MovemetAcceleration  => movemetAcceleration;
    public float MovementStartSpeed  => movementStartSpeed;
    public float RotationMaxSpeed  => rotationMaxSpeed;
    public float FuelConsumption  => fuelConsumption;
}
