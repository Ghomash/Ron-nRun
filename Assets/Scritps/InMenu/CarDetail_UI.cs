using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
public class CarDetail_UI : MonoBehaviour
{
    private int carIndex;
    public CarData carData { get; private set; }

    [SerializeField]private Image carImage;
    [SerializeField]private Button button;
    [SerializeField]private  TextMeshProUGUI buttonText;
    public void SetDetail(CarData carData, int carIndex)
    {
        this.carData = carData;
        this.carIndex = carIndex;

        carImage.sprite = carData.CarSprite;
        if(carIndex != GameManager.selectedCarIndex)
        {
            Deselect();
        }
        else
        {
            Select();
        }
    }
    public void Deselect()
    {
        button.interactable = true;
        if (carData.IsUnlock)
        {
            carImage.color = Color.gray;
            buttonText.text = "Select";
        }
        else
        {
            carImage.color = new Color(.33f,.33f,.33f,1);
            buttonText.text = "<sprite index=\"0\">" + carData.PriceCoin;
        }
    }
    public void Select()
    {
        button.interactable = false;
        buttonText.text = "Selected";
        carImage.color = Color.white;
    }
    public void OnClick()
    {
        if (carData.IsUnlock)
        {
            if(carIndex != GameManager.selectedCarIndex)
            {
                MenuManager.instance.SelectCar(carIndex);
                Select();
            }
        }
        else
        {
            var canBuy = MenuManager.instance.BuyCar(carIndex);
            if (canBuy)
            {
                ///play some effect
                Select();
            }
            else
            {
                ///beeb sound
            }
        }
    }
    
}
