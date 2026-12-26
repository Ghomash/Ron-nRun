using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class LayerUtility
{
    public static LayerMask layer_car { get; private set; } = 6;
    public static LayerMask layer_road { get; private set; } = 7;
    public static LayerMask layer_negativeFloor { get; private set; } = 8;
    public static LayerMask layer_interactableObjectInRoad { get; private set; } = 9;
    public static LayerMask layer_item { get; private set; } = 10;
    public static LayerMask layer_interactableItem { get; private set; } = 11;
}
