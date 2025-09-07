using Unity.Collections;
using UnityEngine;
[RequireComponent(typeof(Rigidbody2D))]
public class Pickup : Followable, NetworkedObject
{
	public ushort ID { get; set; }
	bool NetworkedObject.everUpdated { get; set; }
	[SerializeField] float maxDist = .1f;
	Rigidbody2D rb;
	private void Awake()
	{
		rb = GetComponent<Rigidbody2D>();
	}

	private void OnTriggerEnter2D(Collider2D collision)
	{
		if (!Networking.IsServer)
		{
			return;
		}
		if(collision.transform.tag == "Player")
		{
			Followable currentPlayer = collision.transform.GetComponent<Player>();
			if(owner == currentPlayer)
			{
				return;
			}
			int k = 0;
			Followable currentPickup = this;
			while (currentPickup != null)
			{
				if (currentPickup.owner != (Player)currentPlayer)
				{
					currentPickup.owner = (Player)currentPlayer;
				}
				else
				{
					break;
				}
				currentPickup = currentPickup.followedBy;
				if (currentPickup != null && currentPickup.GetType() == typeof(Pickup))
				{
					Debug.Log(((Pickup)currentPickup).ID);
				}
				else
				{
					Debug.Log("not pickup");
				}
				
				k++; if (k > 100) { Debug.LogError("34 hit 100"); break; }
			}
			k = 0;
			while (currentPlayer.followedBy != null)
			{
				currentPlayer = currentPlayer.followedBy;
				k++; if (k > 100) { Debug.LogError("40 hit 100"); break; }
			}

			following = currentPlayer;
			currentPlayer.followedBy = this;
		}
		if (collision.transform.tag == "Base")
		{
			Base @base = collision.GetComponent<Base>();
			@base.addScore();
			if (followedBy)
			{
				followedBy.following = @base;
			}
			if (following)
			{
				following.followedBy = null;
			}
			following = null;
			followedBy = null;
			transform.position = new Vector3(Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize), Random.Range(-SpawnResources.GameWorldSize, SpawnResources.GameWorldSize), 0);
		}
	}
	private void FixedUpdate()
	{
		if (following != null)
		{
			if (Vector2.Distance(transform.position, following.transform.position) > maxDist)
			{
				rb.AddForce((following.transform.position - transform.position).normalized * owner.speed);
			}
		}
	}



	Followable netFollowedBy;
	Followable netFollowing;
	Vector2 netPosition = Vector2.zero;
	[SerializeField] float positionUpdateDistance = 1;

	public void ReceiveData(ref DataStreamReader stream, int from = -1)
	{
		if (!Networking.IsServer)
		{
			byte updateByte = stream.ReadByte();
			Debug.Log(updateByte);
			if ((updateByte & 0x01) != 0)
			{
				Debug.Log("setting position");
				transform.position = new Vector2(stream.ReadFloat(), stream.ReadFloat());
			}
			if ((updateByte & 0x01 << 1) != 0)
			{
				int id = stream.ReadUShort();
				if (id != ushort.MaxValue)
				{
					followedBy = (Followable)Networking.NetworkedObjects[id];
					((Followable)Networking.NetworkedObjects[id]).following = this;
				}
				else
				{
					followedBy = null;
				}
			}
			if ((updateByte & 0x01 << 2) != 0)
			{
				int id = stream.ReadUShort();
				if (id != ushort.MaxValue)
				{
					following = (Followable)Networking.NetworkedObjects[id];
					((Followable)Networking.NetworkedObjects[id]).followedBy = this;
					Followable cur = following;
					int k = 0;
					while (cur.following != null)
					{
						cur = cur.following;
						k++; if (k > 100) { Debug.LogError("117 hit 100"); break; }
					}
					if (cur.GetType() == typeof(Player))
					{
						owner = (Player)cur;
					}
				}
				else
				{
					following = null;
					owner = null;
				}
			}
		}
	}

	public void SendData(ref DataStreamWriter stream, int to = -1)
	{
		if (Networking.IsServer)
		{
			byte updateByte = 0;
			updateByte |= (Vector2.Distance(netPosition, transform.position)	> positionUpdateDistance	? (byte)(0x01)		: (byte)0x00);
			updateByte |= (followedBy											!= netFollowedBy			? (byte)(0x01 << 1)	: (byte)0x00);
			updateByte |= (following											!= netFollowing				? (byte)(0x01 << 2)	: (byte)0x00);
			Debug.Log(updateByte);
			stream.WriteByte(updateByte);

			if (Vector2.Distance(netPosition, transform.position) > positionUpdateDistance) {
				stream.WriteFloat(transform.position.x);
				stream.WriteFloat(transform.position.y);
			}
			if(followedBy != netFollowedBy)
			{
				if (followedBy != null)
				{
					stream.WriteUShort(((NetworkedObject)followedBy).ID);
				}
				else
				{
					stream.WriteUShort(ushort.MaxValue);
				}
			}
			if(following != netFollowing)
			{
				if (following != null)
				{
					stream.WriteUShort(((NetworkedObject)following).ID);
				}
				else
				{
					stream.WriteUShort(ushort.MaxValue);
				}
			}
		}
	}
	public void EndSendData()
	{

		if (Vector2.Distance(netPosition, transform.position) > positionUpdateDistance)
		{
			netPosition = transform.position;
		}
		netFollowedBy = followedBy;
		netFollowing = following;
	}
	public bool shouldUpdate()
	{
		return 
			Networking.IsServer && 
			(Vector2.Distance(netPosition, transform.position) > positionUpdateDistance || 
			followedBy != netFollowedBy || 
			following != netFollowing);
	}
}
