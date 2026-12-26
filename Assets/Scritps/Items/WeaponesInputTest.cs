using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Amulay.Utility;

namespace Amulay.Rob
{
    public class WeaponesInputTest : MonoBehaviour
    {
        private CarController car;
        [SerializeField] private Missle missle;
        [SerializeField] private Mine minePrefab;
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


            //TODO:Remove this. this is for test
            {
                //TODO: use event system
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    //TODO:Remove this. this is for test
                    foreach (var car in CarController.cars)
                    {
                        if (car == this.car)
                            continue;
                        car.rigidbody.AddExplosionForce(70000, transform.position, 5);
                    }
                }
                if (Input.GetKeyDown(KeyCode.E))
                {
                    car.rigidbody.AddRelativeForce(Vector3.up * 1000f, ForceMode2D.Impulse);
                }

                if (Input.GetKeyDown(KeyCode.F))
                {
                    car.AddItemEffect(new Item(new CarItemExteraEffect(0, 0, 1, 2, 2, 0)), .5f);
                }

                if (Input.GetKeyDown(KeyCode.G))
                {
                    car.AddItemEffect(new Item(new CarItemExteraEffect(0, 0, 0, 1, 0, 0)), .5f);
                }


                if (Input.GetKeyDown(KeyCode.Q))
                {
                    if (Missle.pool == null)
                    {
                        var missle = Instantiate(this.missle, car.transform.position + car.transform.up * 2, car.transform.rotation);
                        missle.Shoot(car);
                    }
                    else
                    {
                        var missle = Missle.pool.acquire;
                        missle.transform.SetPositionAndRotation(car.transform.position + car.transform.up * 2, car.transform.rotation);
                        missle.Shoot(car);
                    }

                }

                if (Input.GetKeyDown(KeyCode.R))
                {
                    var minePrefab = Instantiate(this.minePrefab, car.transform.position + -car.transform.up * 2, car.transform.rotation);
                }
            }
        }

        //TODO:Remove this. this is for test
        private void FixedUpdate()
        {
            if (Input.GetKey(KeyCode.LeftShift))
            {
                car.rigidbody.AddRelativeForce(Vector3.up * 1000f);
            }
        }
    }
}