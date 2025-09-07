using UnityEngine;
using Unity.Collections;
using Unity.Networking.Transport;
using System.Collections;
using System.Collections.Generic;
public class Networking : MonoBehaviour
{
#if UNITY_SERVER || UNITY_EDITOR
	public static bool IsServer = true;
#else
	public static bool IsServer = false;
#endif
	static public bool connected = false;
	public static int MyID = -1;
	[SerializeField] string IP;
	[SerializeField] ushort PORT;
	[SerializeField] GameObject basePrefab;
	[SerializeField] GameObject playerPrefab;
	[SerializeField] CameraFollow cam;
	NetworkDriver Driver;
	NativeList<NetworkConnection> Connections;
	NetworkConnection Connection;
	

	public static List<NetworkedObject> NetworkedObjects = new List<NetworkedObject>();
	public float updateInterval = 0.1f;

	public static Networking instance;
	private void Awake()
	{
		instance = this;
	}

	// Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		Debug.Log("IsServer = " + IsServer);
		NetworkSettings settings = new NetworkSettings();
		settings.WithNetworkConfigParameters(sendQueueCapacity: 8192, receiveQueueCapacity: 8192);
		Driver = NetworkDriver.Create(new WebSocketNetworkInterface(),settings);
		
		if (IsServer)
		{
			Connections = new NativeList<NetworkConnection>(16, Allocator.Persistent);

			if (Driver.Bind(NetworkEndpoint.AnyIpv4.WithPort(PORT)) != 0)
			{
				Debug.LogError("Failed to bind port");
				return;
			}
			Driver.Listen();
		}
		else
		{
			//Connection = Driver.Connect(NetworkEndpoint.Parse(IP,PORT));
			Connection = Driver.Connect(NetworkEndpoint.LoopbackIpv4.WithPort(PORT));
		}
	}
	void OnDestroy()
	{
		if (Driver.IsCreated)
		{
			Driver.Dispose();
			Connections.Dispose();
		}
	}
	// Update is called once per frame
	void Update()
	{
		
		Driver.ScheduleUpdate().Complete();

		if (IsServer)
		{
			for (int i = Connections.Length-1; i >= 0; i--)
			{
				if (!Connections[i].IsCreated)
				{
					Connections.RemoveAt(i);
				}
				else
				{
					break;
				}
			}

			NetworkConnection con;
			while ((con = Driver.Accept()) != default)
			{
				int newUserID = Connections.IndexOf<NetworkConnection, NetworkConnection>(default);
				if (newUserID != -1)
				{
					Connections[newUserID] = con;
				}
				else {
					newUserID = Connections.Length;
					Connections.Add(con);
				}
				
				Driver.BeginSend(NetworkPipeline.Null, con, out var writer);
				writer.WriteUShort((ushort)newUserID);
				Driver.EndSend(writer);
				
				connected = true;
				while(NetworkedObjects.Count <= SpawnResources.instance.maxResources + newUserID * 2 + 1)
				{
					NetworkedObjects.Add(null);
				}
				Random.InitState(newUserID);
				Vector2 BasePosition = new Vector2(Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize), Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize));
				GameObject player = GameObject.Instantiate(playerPrefab, BasePosition, Quaternion.identity, null);
				player.GetComponent<RandomColor>().seed = newUserID;
				player.GetComponent<Player>().OwnerID = newUserID;
				NetworkedObjects[SpawnResources.instance.maxResources + newUserID * 2] = player.GetComponent<NetworkedObject>();
				NetworkedObjects[SpawnResources.instance.maxResources + newUserID * 2].ID = (ushort)(SpawnResources.instance.maxResources + newUserID * 2);

				GameObject baseObj = GameObject.Instantiate(basePrefab, BasePosition, Quaternion.identity, null);
				baseObj.GetComponent<RandomColor>().seed = newUserID;
				NetworkedObjects[SpawnResources.instance.maxResources + newUserID * 2 + 1] = baseObj.GetComponent<NetworkedObject>();
				NetworkedObjects[SpawnResources.instance.maxResources + newUserID * 2 + 1].ID = (ushort)(SpawnResources.instance.maxResources + newUserID * 2 + 1);

				foreach (NetworkedObject no in NetworkedObjects)
				{
					if (no.everUpdated)
					{
						Driver.BeginSend(NetworkPipeline.Null, con, out writer);
						writer.WriteUShort(no.ID);
						NetworkedObjects[no.ID].SendData(ref writer, newUserID);
						Driver.EndSend(writer);
					}
				}
			}

			for (int i = 0; i < Connections.Length; i++)
			{
				if (Connections[i] == default)
				{
					continue;
				}
				DataStreamReader stream;
				NetworkEvent.Type cmd;
				while ((cmd = Driver.PopEventForConnection(Connections[i], out stream)) != NetworkEvent.Type.Empty)
				{
					if (cmd == NetworkEvent.Type.Data)
					{
						int ID = stream.ReadUShort();
						NetworkedObjects[ID].ReceiveData(ref stream, i);
						Debug.Log("ReceivedData for" + ID);
					}
					else if (cmd == NetworkEvent.Type.Disconnect)
					{
						Connections[i] = default;
					}
				}
			}

			foreach (NetworkedObject no in NetworkedObjects)
			{
				if (no != null && no.shouldUpdate())
				{
					for (int i = 0; i < Connections.Length; i++)
					{
						if (Connections[i] == default)
						{
							continue;
						}
						send(no.ID);
					}
				}
			}
		}
		else
		{

			if (!Connection.IsCreated) { 
				return;
			}
			connected = true;
			DataStreamReader stream;
			NetworkEvent.Type cmd;
			while ((cmd = Connection.PopEvent(Driver, out stream)) != NetworkEvent.Type.Empty)
			{
				switch (cmd)
				{
					case NetworkEvent.Type.Connect:
						Debug.Log("We are now connected to the server.");
						break;
					case NetworkEvent.Type.Data:
						if (MyID == -1)
						{
							MyID = stream.ReadUShort();
							continue;
						}
						int ID = stream.ReadUShort();
						if (ID >= NetworkedObjects.Count || NetworkedObjects[ID] == null)
						{

							if(ID % 2 == 1)
							{
								while (NetworkedObjects.Count <= ID)
								{
									NetworkedObjects.Add(null);
								}
								int OwnerID = (ID - 1 - SpawnResources.instance.maxResources) / 2;
								Random.InitState(OwnerID);
								Vector2 BasePosition = new Vector2(Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize), Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize));
								GameObject player = GameObject.Instantiate(playerPrefab, BasePosition, Quaternion.identity, null);
								player.GetComponent<Player>().OwnerID = OwnerID;
								player.GetComponent<RandomColor>().seed = OwnerID;
								if (OwnerID == MyID)
								{
									cam.target = player.transform;
								}
								NetworkedObjects[ID - 1] = player.GetComponent<NetworkedObject>();
								NetworkedObjects[ID - 1].ID = (ushort)(ID - 1);
								GameObject baseObj = GameObject.Instantiate(basePrefab, BasePosition, Quaternion.identity, null);
								baseObj.GetComponent<RandomColor>().seed = OwnerID;
								NetworkedObjects[ID] = baseObj.GetComponent<NetworkedObject>();
								NetworkedObjects[ID].ID = (ushort)ID;
							}
							else
							{
								while (NetworkedObjects.Count <= ID+1)
								{
									NetworkedObjects.Add(null);
								}
								int OwnerID = (ID - SpawnResources.instance.maxResources) / 2;
								Random.InitState(OwnerID);
								Vector2 BasePosition = new Vector2(Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize), Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize));
								GameObject player = GameObject.Instantiate(playerPrefab, BasePosition, Quaternion.identity, null);
								player.GetComponent<Player>().OwnerID = OwnerID;
								player.GetComponent<RandomColor>().seed = OwnerID;
								if (OwnerID == MyID)
								{
									cam.target = player.transform;
								}
								NetworkedObjects[ID] = player.GetComponent<NetworkedObject>();
								NetworkedObjects[ID].ID = (ushort)ID;
								GameObject baseObj = GameObject.Instantiate(basePrefab, BasePosition, Quaternion.identity, null);
								baseObj.GetComponent<RandomColor>().seed = OwnerID;
								NetworkedObjects[ID + 1] = baseObj.GetComponent<NetworkedObject>();
								NetworkedObjects[ID + 1].ID = (ushort)(ID + 1);
							}
						}
						NetworkedObjects[ID].ReceiveData(ref stream);
						break;
					case NetworkEvent.Type.Disconnect:
						ID = stream.ReadUShort();
						NetworkedObjects[ID].ReceiveData(ref stream);
						Debug.Log("Disconnecting...");
						Application.Quit();
						break;
				}
			}

			foreach (NetworkedObject no in NetworkedObjects)
			{
				if (no != null && no.shouldUpdate())
				{
					Debug.Log(no.ID);
					send(no.ID);
				}
			}
		}
	}








	public void send(int ID)
	{
		if (IsServer)
		{
			for (int i = 0; i < Connections.Length; i++)
			{
				Driver.BeginSend(NetworkPipeline.Null, Connections[i], out var writer);
				writer.WriteUShort((ushort)ID);
				NetworkedObjects[ID].SendData(ref writer, i);
				Driver.EndSend(writer);
			}
			NetworkedObjects[ID].EndSendData();
		}
		else
		{
			Driver.BeginSend(NetworkPipeline.Null, Connection, out var writer);
			writer.WriteUShort((ushort)ID);
			NetworkedObjects[ID].SendData(ref writer);
			Driver.EndSend(writer);
			NetworkedObjects[ID].EndSendData();
		}
	}
}


public interface NetworkedObject
{
	ushort ID { get; set; }
	public bool everUpdated { get; protected set; }
	public void ReceiveData(ref DataStreamReader stream, int from = -1);
	public void SendData(ref DataStreamWriter stream, int to = -1);
	public void EndSendData();
	bool shouldUpdate();
	
}
