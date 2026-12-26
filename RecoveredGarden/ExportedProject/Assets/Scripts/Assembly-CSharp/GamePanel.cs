using UnityEngine;
using UnityEngine.UI;

public class GamePanel : BasePanel
{
	public Button quit;

	public Text wave;

	public Text money;

	public Image hp;

	private int maxHp = 10;

	private int nowHp = 10;

	public float width = 560f;

	public int nowMoney;

	protected override void Init()
	{
		quit.onClick.AddListener(() =>
		{
			PanelMgr.Instance.HidePanel<GamePanel>();
			PanelMgr.Instance.ShowPanel<StartPanel>();
		});
	}

	public void Hit(int hit)
	{
		nowHp -= hit;
		hp.rectTransform.sizeDelta = new Vector2(width * (float)nowHp / (float)maxHp, 55f);
	}

	public void Changemoney(int money)
	{
		nowMoney += money;
		this.money.text = nowMoney.ToString();
	}
}
