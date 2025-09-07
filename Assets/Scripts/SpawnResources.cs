using UnityEngine;
using Unity.Networking.Transport;
public class SpawnResources : MonoBehaviour
{
	public static SpawnResources instance;
	public int maxResources = 100;
	[SerializeField] GameObject resourcePrefab;
	public GameObject[] resources;
	public const int GameWorldSize = 49;
	private void Awake()
	{
		instance = this;
		resources = new GameObject[maxResources];

		for (int i = 0; i < resources.Length; i++)
		{
			resources[i] = GameObject.Instantiate(resourcePrefab, transform);
			Random.InitState(i);
			resources[i].transform.position = new Vector3(Random.Range(-GameWorldSize, GameWorldSize), Random.Range(-GameWorldSize, GameWorldSize), 0);
			resources[i].GetComponent<RandomColor>().seed = i;
			while (Networking.NetworkedObjects.Count <= i)
			{
				Networking.NetworkedObjects.Add(null);
			}
			Networking.NetworkedObjects[i] = resources[i].GetComponent<NetworkedObject>();
			Networking.NetworkedObjects[i].ID = (ushort)i;
			//resources[i].SetActive(false);
		}
		Debug.Log("connecting server...");

	}
}
