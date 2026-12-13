using UnityEngine;

namespace Piso13.Realidad
{
    /// <summary>
    /// Rota las manecillas del Reloj Pentagrama de manera continua en sentido antihorario.
    /// </summary>
    public sealed class P13ClockHandsRotator : MonoBehaviour
    {
        [Header("Velocidades de rotación (grados por segundo, antihorario)")]
        [SerializeField] public float SecondHandSpeed = 120f;
        [SerializeField] public float MinuteHandSpeed = 24f;
        [SerializeField] public float HourHandSpeed = 4f;

        private Transform secondHand;
        private Transform minuteHand;
        private Transform hourHand;
        private Transform centerPivot;
        private bool rotateAroundCenter;

        void Awake()
        {
            FindHands();
        }

        public void FindHands()
        {
            secondHand = null;
            minuteHand = null;
            hourHand = null;
            centerPivot = null;
            rotateAroundCenter = false;

            // 1. Búsqueda legacy (NEXO_Reloj)
            secondHand = transform.Find("NEXO_Reloj/NEXO_Segundero");
            minuteHand = transform.Find("NEXO_Reloj/NEXO_Minutera");
            hourHand = transform.Find("NEXO_Reloj/NEXO_Horaria");

            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (secondHand == null && t.name.Contains("Segundero")) secondHand = t;
                if (minuteHand == null && t.name.Contains("Minutera")) minuteHand = t;
                if (hourHand == null && t.name.Contains("Horaria")) hourHand = t;
            }

            // 2. Modelo v2 (Clock_Pentagram_v2: Cube.002 = aguja roja, Cube = minutera, Cube.001 = horaria, Cylinder.001/Circle = centro)
            if (secondHand == null && minuteHand == null && hourHand == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Cube.002") secondHand = t;
                    else if (t.name == "Cube") minuteHand = t;
                    else if (t.name == "Cube.001") hourHand = t;
                    else if (t.name == "Cylinder.001") centerPivot = t;
                    else if (centerPivot == null && t.name == "Circle") centerPivot = t;
                }
                rotateAroundCenter = secondHand != null || minuteHand != null || hourHand != null;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;

            if (rotateAroundCenter)
            {
                Vector3 pivot = centerPivot != null ? centerPivot.position : transform.position;
                Vector3 axis = transform.forward;
                if (secondHand != null) secondHand.RotateAround(pivot, axis, SecondHandSpeed * dt);
                if (minuteHand != null) minuteHand.RotateAround(pivot, axis, MinuteHandSpeed * dt);
                if (hourHand != null) hourHand.RotateAround(pivot, axis, HourHandSpeed * dt);
                return;
            }

            // En el sistema de coordenadas locales con normal +Z, una rotación positiva en Z gira en sentido antihorario.
            if (secondHand != null)
            {
                secondHand.Rotate(0f, 0f, SecondHandSpeed * dt, Space.Self);
            }

            if (minuteHand != null)
            {
                minuteHand.Rotate(0f, 0f, MinuteHandSpeed * dt, Space.Self);
            }

            if (hourHand != null)
            {
                hourHand.Rotate(0f, 0f, HourHandSpeed * dt, Space.Self);
            }
        }
    }
}
