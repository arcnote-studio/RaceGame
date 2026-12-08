using UnityEngine;

// 動作確認用：オブジェクトをゆっくり回すだけ
public class Spinner : MonoBehaviour
{
    public Vector3 speed = new Vector3(15f, 45f, 0f);

    void Update()
    {
        transform.Rotate(speed * Time.deltaTime);
    }
}
