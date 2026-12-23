using System;using System.IO;using System.Net;class Check{        internal static void DownloadHttps(string url,string path,long limit,Action<long> progress)
        {
            var uri=new Uri(url,UriKind.Absolute);
            for(int hop=0;hop<=8;hop++)
            {
                if(uri.Scheme!=Uri.UriSchemeHttps || uri.UserInfo.Length>0)
                    throw new InvalidDataException("Для загрузки требуется HTTPS.");
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.AllowAutoRedirect=false;
                req.Timeout=req.ReadWriteTimeout=30000;
                req.UserAgent="VIsion";
                using(var response=(HttpWebResponse)req.GetResponse())
                {
                    int code=(int)response.StatusCode;
                    if(code==301 || code==302 || code==303 || code==307 || code==308)
                    {
                        string target=response.Headers["Location"];
                        if(string.IsNullOrWhiteSpace(target))throw new InvalidDataException();
                        uri=new Uri(uri,target);
                        continue;
                    }
                    if(code!=200 || response.ContentLength>limit)throw new InvalidDataException();
                    using(var stream=response.GetResponseStream())
                    using(var file=new FileStream(path,FileMode.CreateNew))
                    {
                        byte[] buffer=new byte[65536];int n;long last=0;
                        while((n=stream.Read(buffer,0,buffer.Length))>0)
                        {
                            if(file.Length+n>limit)throw new InvalidDataException();
                            file.Write(buffer,0,n);
                            if(progress!=null && file.Length-last>=524288){last=file.Length;progress(last);}
                        }
                        if(response.ContentLength>=0 && file.Length!=response.ContentLength)
                            throw new EndOfStreamException();
                    }
                    return;
                }
            }
            throw new InvalidDataException("Слишком много перенаправлений.");
        }

static void Main(){foreach(string url in new[]{"http://example.invalid","file:///C:/invalid","https://user@example.invalid"}){try{DownloadHttps(url,"unused",1,null);throw new Exception();}catch(InvalidDataException){Console.WriteLine("Rejected "+url);}}}}
