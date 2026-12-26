using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Amulay.Utility;

namespace Amulay.Rob
{
    public class PlayerCarInput : BaseCarInput
    {
        private CarController car;
        public override event Action onUseItem;
        [SerializeField] private Missle missle;
        //TODO:Remove this. this is for test

        private void Awake()
        {
            car = GetComponent<CarController>();
        }

        private void Update()
        {
            InputUpdate();
        }

        private void InputUpdate()
        {
            gas = Input.GetAxis("Vertical");
            steer = Input.GetAxis("Horizontal");


        }
    }
}