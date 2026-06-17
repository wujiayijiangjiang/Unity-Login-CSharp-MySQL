using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Text;
using UnityEngine.SceneManagement;

public class LoginManager : MonoBehaviour
{
    public string targetSceneName = "引导页";

    // 输入框、提示文本拖入赋值
    public InputField usernameInput;
    public InputField passwordInput;
    public Text tipText;
    private readonly string LoginUrl = "http://localhost:8080/api/User";

    // 请求锁：标记是否正在发送注册请求
    private bool isRegistering = false;

    // 注册按钮绑定的点击事件
    public void OnRegisterBtnClick()
    {
        // 正在请求中，直接拦截重复点击
        if (isRegistering)
        {
            tipText.text = "注册处理中，请勿重复点击！";
            return;
        }

        // 去除账号首尾空格，避免隐形重复
        string userName = usernameInput.text.Trim();
        string userPwd = passwordInput.text.Trim();

        if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(userPwd))
        {
            tipText.text = "账号密码不能为空";
            return;
        }

        // 上锁，禁止再次发起请求
        isRegistering = true;
        StartCoroutine(RegisterRequest(userName, userPwd));
    }

    // 注册网络协程
    private IEnumerator RegisterRequest(string username, string password)
    {
        tipText.text = "注册请求中...";
        string jsonData = $"{{\"Username\":\"{username}\",\"Password\":\"{password}\"}}";
        byte[] postBytes = Encoding.UTF8.GetBytes(jsonData);

        using (UnityWebRequest req = new UnityWebRequest($"{LoginUrl}/register", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(postBytes);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                string response = req.downloadHandler.text;
                if (response.Contains("\"success\":true"))
                {
                    tipText.text = "注册成功！";
                }
                else
                {
                    tipText.text = response;
                }
            }
            else
            {
                tipText.text = "网络异常：" + req.error;
            }
        }

        // 请求完全结束，解锁按钮
        isRegistering = false;
    }

    // 登录方法（附带防重复，可选）
    public void OnLoginBtnClick()
    {
        string user = usernameInput.text.Trim();
        string pwd = passwordInput.text.Trim();
        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pwd))
        {
            tipText.text = "账号密码不能为空";
            return;
        }
        StartCoroutine(LoginRequest(user, pwd));
    }

    private IEnumerator LoginRequest(string username, string password)
    {
        tipText.text = "登录请求中...";
        string json = $"{{\"Username\":\"{username}\",\"Password\":\"{password}\"}}";
        byte[] postData = Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest req = new UnityWebRequest($"{LoginUrl}/login", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(postData);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                string res = req.downloadHandler.text;
                if (res.Contains("\"success\":true"))
                {
                    tipText.text = "登录成功";
                    SceneManager.LoadScene(targetSceneName);
                }
                else
                {
                    tipText.text = "账号或密码错误";
                }
            }
            else
            {
                tipText.text = "网络请求失败：" + req.error;
            }
        }
    }
}