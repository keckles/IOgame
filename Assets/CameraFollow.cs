using UnityEngine;

public class CameraFollow : MonoBehaviour
{
	public Transform target;
	public float CamSpeed;
    // Update is called once per frame
    void FixedUpdate()
    {
		if (target != null)
		{
			transform.position = Vector3.Lerp(transform.position, target.position + (Vector3.forward * -10), CamSpeed);
		}
    }
}
