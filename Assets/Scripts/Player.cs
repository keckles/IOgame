using UnityEngine;
using System.Runtime.InteropServices;
using Unity.Collections;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D))]
public class Player : Followable, NetworkedObject
{

	public const int maxHP = 100;
	public int hp;
	[SerializeField] SpriteRenderer HPBar;
	public float speed;
	Rigidbody2D rb;
	Keys keys;
	const byte damage = 10;
	public int OwnerID;
	public ushort ID { get; set; }
	bool NetworkedObject.everUpdated { get; set; }

	private void Awake()
	{
		rb = GetComponent<Rigidbody2D>();
	}
	struct Keys
	{
		public bool w;
		public bool a;
		public bool s;
		public bool d;

		public bool AnyDown()
		{
			return w || a || s || d;
		}
		public bool Equals(Keys keys)
		{
			return 
				w == keys.w && 
				a == keys.a && 
				s == keys.s && 
				d == keys.d;
		}
	}

	const float hpWidth = 2.9f;
	const float hpHeight = .15f;
	public void addHP(int val)
	{
		hp = (hp + val);
		if(hp > maxHP)
		{
			hp = maxHP;
		}
		if(hp <= 0)
		{
			die();
		}
		HPBar.size = new Vector2(hpWidth * ((float)hp / (float)maxHP), hpHeight);
		HPBar.transform.localPosition = new Vector3((HPBar.size.x - hpWidth) / 2f, 0, 0);
	}

	void die()
	{
		gameObject.SetActive(false);
	}

	bool inBase = false;
	[SerializeField] float fastLerpDist = 1;
	// Update is called once per frame
	void FixedUpdate()
    {
		if (inBase)
		{
			addHP(1);
		}
		if (OwnerID == Networking.MyID)
		{
			keys.w = Input.GetKey(KeyCode.W);
			keys.a = Input.GetKey(KeyCode.A);
			keys.s = Input.GetKey(KeyCode.S);
			keys.d = Input.GetKey(KeyCode.D);
		}
		Vector2 dir = Vector2.zero;
		if (keys.w)
		{
			dir.y++;
		}
		if (keys.s)
		{
			dir.y--;
		}
		if (keys.a)
		{
			dir.x--;
		}
		if (keys.d)
		{
			dir.x++;
		}
		rb.AddForce(dir.normalized*speed);
		if (!Networking.IsServer)
		{
			Debug.DrawRay(transform.position, dir);
			Debug.DrawRay(netPositon, Vector3.up,Color.blue);
			float dist = Vector2.Distance(transform.position, netPositon);
			if (dist < positionUpdateDistance)
			{
				float speed = Time.deltaTime / ((dist > fastLerpDist) ? 1 : 5);
				if (dir.magnitude > 0)
				{
					transform.position = Vector3.Lerp(transform.position, Vector3.Project(transform.position - (Vector3)netPositon, dir) + (Vector3)netPositon, speed);
				}
				else
				{
					transform.position = Vector3.Lerp(transform.position, netPositon, speed);
				}
			}
			else
			{
				transform.position = Vector3.Lerp(transform.position, netPositon, Time.deltaTime);
			}
		}
    }


	private void OnTriggerEnter2D(Collider2D collision)
	{
		Base @base = collision.GetComponent<Base>();
		if (@base && @base.owner == this)
		{
			inBase = true;
		}
	}
	private void OnTriggerExit2D(Collider2D collision)
	{
		Base @base = collision.GetComponent<Base>();
		if (@base && @base.owner == this)
		{
			inBase = false;
		}
	}
	private void OnCollisionEnter2D(Collision2D collision)
	{
		if(collision.transform.tag == "Player")
		{
			addHP(-damage);
		}
	}
	public void ReceiveData(ref DataStreamReader stream, int from = -1)
	{
		byte keysByte = stream.ReadByte();
		if (OwnerID != Networking.MyID) // users inputs are the determiners
		{
			keys.w = (keysByte & 0x01) != 0;
			keys.a = (keysByte & (0x01 << 1)) != 0;
			keys.s = (keysByte & (0x01 << 2)) != 0;
			keys.d = (keysByte & (0x01 << 3)) != 0;
		}
		if (!Networking.IsServer)
		{
			netPositon = new Vector2(stream.ReadFloat(), stream.ReadFloat());
			if ((keysByte & (0x01 << 7)) != 0)
			{
				hp = stream.ReadByte();
			}
		}
		if (from == -1 || from == OwnerID)
		{
			if ((keysByte & (0x01 << 6)) != 0)
			{
				Debug.Log(keysByte);
				name = stream.ReadFixedString32().ToString();
			}
		}
	}
	[SerializeField] float positionUpdateDistance = 1;
	Keys netKeys;
	Vector2 netPositon = Vector2.zero;
	int netHP = maxHP;
	string netName = "";
	public void SendData(ref DataStreamWriter stream, int to = -1)
	{
		byte keysByte = 0;
		keysByte |= (keys.w ? (byte)(0x01) : (byte)0x00);
		keysByte |= (keys.a ? (byte)(0x01 << 1) : (byte)0x00);
		keysByte |= (keys.s ? (byte)(0x01 << 2) : (byte)0x00);
		keysByte |= (keys.d ? (byte)(0x01 << 3) : (byte)0x00);

		keysByte |= (netHP != hp ? (byte)(0x01 << 7) : (byte)0x00);
		keysByte |= (netName != name ? (byte)(0x01 << 6) : (byte)0x00);

		stream.WriteByte(keysByte);
		if (Networking.IsServer)
		{
			stream.WriteFloat(transform.position.x);
			stream.WriteFloat(transform.position.y);
		}
		if (Networking.IsServer)
		{
			if (netHP != hp)
			{
				stream.WriteByte((byte)hp);
			}
		}

		if (OwnerID == Networking.MyID || Networking.IsServer)
		{
			if (netName != name)
			{
				stream.WriteFixedString32(name);
			}
		}
	}
	float ScheduleUpdate;

	public void EndSendData()
	{
		netKeys = keys;
		netPositon = transform.position;
		netHP = hp;
		netName = name;
	}
	
	public bool shouldUpdate()
	{
		return
			!netKeys.Equals(keys) ||
			Vector2.Distance(transform.position, netPositon) > positionUpdateDistance ||
			netHP != hp ||
			netName != name ||
			(Networking.IsServer && (Vector2)transform.position != netPositon && !netKeys.AnyDown() && rb.linearVelocity.magnitude == 0);
	}
}