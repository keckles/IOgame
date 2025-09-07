using Unity.Collections;
using UnityEngine;

public class Base : Followable, NetworkedObject
{
	public ushort ID { get; set; }
	bool NetworkedObject.everUpdated { get; set; }
	public int score = 10;
	public void addScore()
	{
		score++;
		transform.localScale = Vector3.one*Mathf.Sqrt(score);
	}

	void OnEnable()
	{
		transform.localScale = Vector3.one * Mathf.Sqrt(score);
	}
	int netScore = 10;
	public void ReceiveData(ref DataStreamReader stream, int from = -1)
	{
		if (!Networking.IsServer)
		{
			score = stream.ReadInt();
			transform.localScale = Vector3.one * Mathf.Sqrt(score);
		}
	}

	public void SendData(ref DataStreamWriter stream, int to = -1)
	{
		if (Networking.IsServer)
		{
			stream.WriteInt(score);
		}
	}
	public void EndSendData()
	{
		netScore = score;
	}
	public bool shouldUpdate()
	{
		return Networking.IsServer && (netScore != score);
	}
}
