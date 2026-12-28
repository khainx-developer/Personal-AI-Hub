# Generating ADMIN_PASSWORD_HASH

The API reads the admin password as a PBKDF2-SHA256 hash in the format `pbkdf2-sha256$<iterations>$<base64 salt>$<base64 hash>`, with at least 600000 iterations. Never put the plain password in `.env`.

Run this in a POSIX shell (Git Bash on Windows) with Node.js. It asks for the password without echoing it:

```
node -e "const c=require('crypto');const rl=require('readline');const i=rl.createInterface({input:process.stdin,output:process.stderr});i.question('Password: ',p=>{const s=c.randomBytes(16);const h=c.pbkdf2Sync(p,s,600000,32,'sha256');console.log('pbkdf2-sha256\$600000\$'+s.toString('base64')+'\$'+h.toString('base64'));i.close()})"
```

Copy the printed line into `.env` as `ADMIN_PASSWORD_HASH=...`. In `docker-compose` files and shell exports, keep the value quoted, because it contains `$`.
