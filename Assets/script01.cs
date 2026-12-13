using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class script01 : MonoBehaviour
{
    public float velocidadeTranslacao;
    public float velocidadeRotacao;
    public string nome;

    // Start is called before the first frame update
    void Start()
    {
        nome = "Evertom";
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKey("w"))
        {
            transform.Translate(0, 0, velocidadeTranslacao);
        }
        if (Input.GetKey("d"))
        {
            transform.Rotate(0, velocidadeRotacao, 0);
        }
    }
}
