using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    private Rigidbody rb;
    private int scoreCount = 0;
    //[SerializeField] private float movementX;
    //[SerializeField] private float movementY;
    //[SerializeField] private float speed = 0;
    public TextMeshProUGUI scoreCountText;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        SetCountText();
    }
    //private void FixedUpdate()
    //{
    //    Vector3 movement = new Vector3(movementX, 0.0f, movementY);
    //    rb.AddForce(movement * speed);
    //}

    //void OnMove(InputValue movementValue)
    //{
    //    Vector2 movementVector = movementValue.Get<Vector2>();
    //    movementX = movementVector.x;
    //    movementY = movementVector.y;
    //}
    void SetCountText()
    {
        scoreCountText.text = "Score: " + scoreCount.ToString();
    }
    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("PickUp"))
        {
            other.gameObject.SetActive(false);
            scoreCount = scoreCount + 1;
            SetCountText();
        }
        
    }
}
