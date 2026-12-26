using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amulay.Rob
{
    public class BaseCarInput : MonoBehaviour
    {
        public float gas { get; protected set; } = 0;
        public float steer { get; protected set; } = 0;

        public virtual event Action onUseItem;
    }
}