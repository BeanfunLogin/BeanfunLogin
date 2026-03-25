using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using Newtonsoft.Json.Linq;
using System.Threading;
using System.Web;
using Newtonsoft.Json;

namespace BeanfunLogin
{
    public partial class BeanfunClient : WebClient
    {

        private string RegularLogin(string id, string pass, string skey)
        {
            try
            {
                string response = this.DownloadString("https://tw.newlogin.beanfun.com/login/id-pass_form.aspx?skey=" + skey);
                Regex regex = new Regex("id=\"__VIEWSTATE\" value=\"(.*)\" />");
                if (!regex.IsMatch(response))
                    {this.errmsg = "LoginNoViewstate"; return null;}
                string viewstate = regex.Match(response).Groups[1].Value;

                regex = new Regex("id=\"__EVENTVALIDATION\" value=\"(.*)\" />");
                if (!regex.IsMatch(response))
                    { this.errmsg = "LoginNoEventvalidation"; return null; }
                string eventvalidation = regex.Match(response).Groups[1].Value;
                regex = new Regex("id=\"__VIEWSTATEGENERATOR\" value=\"(.*)\" />");
                if (!regex.IsMatch(response))
                { this.errmsg = "LoginNoViewstateGenerator"; return null; }
                string viewstateGenerator = regex.Match(response).Groups[1].Value;

                NameValueCollection payload = new NameValueCollection();
                payload.Add("__EVENTTARGET", "");
                payload.Add("__EVENTARGUMENT", "");
                payload.Add("__VIEWSTATE", viewstate);
                payload.Add("__VIEWSTATEGENERATOR", viewstateGenerator);
                payload.Add("__EVENTVALIDATION", eventvalidation);
                payload.Add("t_AccountID", id);
                payload.Add("t_Password", pass);
                payload.Add("btn_login", "登入");

                response = Encoding.UTF8.GetString(this.UploadValues("https://tw.newlogin.beanfun.com/login/id-pass_form.aspx?skey=" + skey, payload));

                regex = new Regex("akey=(.*)");
                if (!regex.IsMatch(this.ResponseUri.ToString()))
                { this.errmsg = "LoginNoAkey"; return null; }
                string akey = regex.Match(this.ResponseUri.ToString()).Groups[1].Value;

                return akey;
            }
            catch (Exception e)
            {
                this.errmsg = "LoginUnknown\n\n" + e.Message + "\n" + e.StackTrace;
                return null;
            }
        }

        public class QRCodeClass
        {
            public string skey;
            public Bitmap bitmap;
        }
        public class InitLoginInfo
        {
            public InitLoginInfoResultData ResultData { get; set; }
            public int Result { get; set; }
            public string APICheckFlag { get; set; }
            public string APIVersion { get; set; }
            public int ErrorSeqNum { get; set; }
            public int StatusCode { get; set; }
            public int ResultCode { get; set; }
            public int ResultMessageCode { get; set; }
            public string LogMessage { get; set; }
            public string ResultMessage { get; set; }
        }

        public class InitLoginInfoResultData
        {
            public string QRImage { get; set; }
            public bool IsHK { get; set; }
            public bool IsRecaptcha { get; set; }
            public string RecaptchaV2PublicKey { get; set; }
            public bool IsOTP { get; set; }
            public string DeepLink { get; set; }
        }

        public QRCodeClass GetQRCodeValue(string skey)
        {
            try
            {
                string response = this.DownloadString($"https://login.beanfun.com/Login/Index?pSKey={skey}");
                response = this.DownloadString($"https://login.beanfun.com/Login/InitLogin");
                var json = JsonConvert.DeserializeObject<InitLoginInfo>(response);
                QRCodeClass res = new QRCodeClass();
                res.skey = skey;
                res.bitmap = new Bitmap(new MemoryStream(Convert.FromBase64String(json.ResultData.QRImage)));
                return res;
            }
            catch
            {
                return null;
            }
        }

        private string QRCodeLogin(QRCodeClass qrcodeclass)
        {
            try
            {
                string skey = qrcodeclass.skey;
                
                this.Headers.Set("Referer", @"https://tw.newlogin.beanfun.com/login/qr_form.aspx?skey=" + skey);
                this.redirect = false;
                byte[] tmp2 = this.DownloadData("https://tw.newlogin.beanfun.com/login/qr_step2.aspx?skey=" + skey);
                this.redirect = true;
                string response2 = Encoding.UTF8.GetString(tmp2);
                Debug.Write(response2);
                Regex regex2 = new Regex("akey=(.*)&authkey");
                if (!regex2.IsMatch(response2))
                { this.errmsg = "AKeyParseFailed"; return null; }
                string akey = regex2.Match(response2).Groups[1].Value;

                regex2 = new Regex("authkey=(.*)&");
                if (!regex2.IsMatch(response2))
                { this.errmsg = "authkeyParseFailed"; return null; }
                string authkey = regex2.Match(response2).Groups[1].Value;
                Debug.WriteLine(authkey);
                string test = this.DownloadString("https://tw.newlogin.beanfun.com/login/final_step.aspx?akey="+akey+"&authkey="+ authkey+"&bfapp=1");
                return akey;
            }
            catch (Exception e)
            {
                this.errmsg = "LoginUnknown\n\n" + e.Message + "\n" + e.StackTrace;
                return null;
            }
        }

        public int QRCodeCheckLoginStatus(QRCodeClass qrcodeclass)
        {
            try
            {
                string skey = qrcodeclass.skey;
                this.Headers.Set("Referer", $"https://login.beanfun.com/Login/Index?pSKey={skey}");
                string response = this.DownloadString($"https://login.beanfun.com/QRLogin/CheckLoginStatus");
                try
                {
                    var json = JsonConvert.DeserializeObject<InitLoginInfo>(response);
                    string result = json.ResultMessage; 
                    if (result == "Failed")
                        return 0;
                    else if (result == "Wait Login")
                        return 0;
                    else if (result == "Token Expired")
                    {
                        //this.errmsg = "登入逾時，請重新取得QRCode";
                        return -2;
                    }
                    else if (result == "Success")
                        return 1;
                    else
                    {
                        this.errmsg = response;
                        return -1;
                    }
                }
                catch
                {
                    this.errmsg = "LoginJsonParseFailed"; 
                    return -1;
                }
            }
            catch (Exception e)
            {
                this.errmsg = "Network Error on QRCode checking login status\n\n" + e.Message + "\n" + e.StackTrace;
            }

            return -1;
        }

        public string GetSessionkey()
        {
            string response = this.DownloadString($"https://tw.beanfun.com/beanfun_block/bflogin/default.aspx?service=999999_T0&dt={GetCurrentTime()}8&url=https%3A//tw.beanfun.com/");
            //this.DownloadString(this.ResponseHeaders["Location"]);
            //this.DownloadString(this.ResponseHeaders["Location"]);
            //response = this.ResponseHeaders["Location"];
            response = this.ResponseUri.ToString();
            if (response == null)
            { this.errmsg = "LoginNoResponse"; return null; }
            Regex regex = new Regex("skey=(.*)&display");
            if (!regex.IsMatch(response))
            { this.errmsg = "LoginNoSkey"; return null; }
            return regex.Match(response).Groups[1].Value;
        }

        public void Login(string id, string pass, int loginMethod, QRCodeClass qrcodeClass = null, string service_code = "610074", string service_region = "T9")
        {
            this.webtoken = null;
            try
            {
                string response = null;
                string skey = null;
                string akey = null;
                if (loginMethod == (int)LoginMethod.QRCode)
                {
                    skey = qrcodeClass.skey;
                }
                else
                {
                    skey = GetSessionkey();
                }

                switch (loginMethod)
                {
                    case (int)LoginMethod.Regular:
                        akey = RegularLogin(id, pass, skey);
                        break;
                    case (int)LoginMethod.QRCode:
                        akey = QRCodeLogin(qrcodeClass);
                        break;
                    default:
                        this.errmsg = "LoginNoMethod";
                        return;
                }
                if (akey == null)
                    return;

                NameValueCollection payload = new NameValueCollection();
                payload.Add("SessionKey", skey);
                payload.Add("AuthKey", akey);
                Debug.WriteLine(skey);
                Debug.WriteLine(akey);
                response = Encoding.UTF8.GetString(this.UploadValues("https://tw.beanfun.com/beanfun_block/bflogin/return.aspx", payload));
                Debug.WriteLine(response);
                response = this.DownloadString("https://tw.beanfun.com/" + this.ResponseHeaders["Location"]);
                Debug.WriteLine(response);
                Debug.WriteLine(this.ResponseHeaders);

                this.webtoken = this.GetCookie("bfWebToken");
                if (this.webtoken == "")
                { this.errmsg = "LoginNoWebtoken"; return; }

                GetAccounts(service_code, service_region, false);
            }
            catch (Exception e)
            {
                if (e is WebException)
                {
                    this.errmsg = "網路連線錯誤，請檢查官方網站連線是否正常。" + e.Message;
                }
                else
                {
                    this.errmsg = "LoginUnknown\n\n" + e.Message + "\n" + e.StackTrace;
                }
                return;
            }
        }

        public void Logout()
        {
            string response = this.DownloadString("https://tw.beanfun.com/generic_handlers/remove_bflogin_session.ashx");
            //response = this.DownloadString("https://tw.newlogin.beanfun.com/logout.aspx?service=999999_T0");
            NameValueCollection payload = new NameValueCollection();
            payload.Add("web_token", "1");
            this.UploadValues("https://tw.newlogin.beanfun.com/generic_handlers/erase_token.ashx", payload);
        }
    }
}
