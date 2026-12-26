using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Amulay.Rob
{
    public class Item
    {
        public CarItemExteraEffect data { get; protected set; }
        public Item(CarItemExteraEffect data)
        {
            this.data = data;
        }
    }
}