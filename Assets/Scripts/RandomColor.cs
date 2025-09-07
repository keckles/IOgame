using UnityEngine;

public class RandomColor : MonoBehaviour
{
	[SerializeField] SpriteRenderer Outline;
	[SerializeField] SpriteRenderer Body;
	public int seed = -1;
    void Start()
    {
        if (seed != -1)
		{
			Random.InitState(seed);
		}
		float color = Random.Range(0, 1f);
		Body.color = Color.HSVToRGB(color, 1, 1);
		Outline.color = Color.HSVToRGB(color, 1, .8f);

	}

}
