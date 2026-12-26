using UnityEngine;

public class LoadSpire
{
	private static LoadSpire instance = new LoadSpire();

	public static LoadSpire Instance => instance;

	public Sprite LoadMultiple(string str, int i)
	{
		return Resources.LoadAll<Sprite>(str)[i];
	}
}
