# The site

[dev.terrible.fail/applecat](https://dev.terrible.fail/applecat/) has the home page, the guides in `docs/guide` for the stable version and for development builds, and the scripts and plugins. AppleCat reads its list of those from there too.

`scripts/site/build.sh` builds it. The [site workflow](../.github/workflows/site.yml) runs that on pushes that change the guides, once a day for new scripts and plugins, and when started by hand.

## How it reaches the server

The workflow signs in to `kuupiaq.social` as `applecat-deploy`, whose key can only run `scripts/site/receive.sh`. That unpacks the site into `/srv/applecat-site` and switches the `current` link to it, so nobody gets half of one. `/var/www/dev.terrible.fail/applecat` is a link to `current`.

The key is the secret `SITE_DEPLOY_KEY` of this repository, and the server's own key is `SITE_KNOWN_HOSTS`.

## Setting it up

On the server, as root, with `receive.sh` copied to `/root`:

```sh
useradd --system --create-home --home-dir /srv/applecat-deploy --shell /bin/sh applecat-deploy
install -d -o applecat-deploy -g applecat-deploy -m 755 /srv/applecat-site
install -o root -g root -m 755 /root/receive.sh /usr/local/bin/applecat-site-receive
ln -s /srv/applecat-site/current /var/www/dev.terrible.fail/applecat
```

The key, also for replacing it with a new one:

```sh
ssh-keygen -t ed25519 -N '' -C 'applecat site workflow' -f /root/applecat-deploy-key
install -d -o applecat-deploy -g applecat-deploy -m 700 /srv/applecat-deploy/.ssh
printf 'command="/usr/local/bin/applecat-site-receive",restrict %s\n' "$(cat /root/applecat-deploy-key.pub)" > /srv/applecat-deploy/.ssh/authorized_keys
chown applecat-deploy:applecat-deploy /srv/applecat-deploy/.ssh/authorized_keys
chmod 600 /srv/applecat-deploy/.ssh/authorized_keys
```

Then, from a computer where the GitHub CLI is signed in, straight into the secrets, and off the server:

```sh
ssh root@kuupiaq.social cat /root/applecat-deploy-key | gh secret set SITE_DEPLOY_KEY -R CatsAreCool710/applecat.windows
ssh root@kuupiaq.social 'sed "s/^/kuupiaq.social /" /etc/ssh/ssh_host_ed25519_key.pub' | gh secret set SITE_KNOWN_HOSTS -R CatsAreCool710/applecat.windows
ssh root@kuupiaq.social rm /root/applecat-deploy-key
```

## Going back

The site before the current one is kept. On the server: `ln -sfn /srv/applecat-site/site.NAME /srv/applecat-site/current`.
