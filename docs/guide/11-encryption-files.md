# Encryption and files

Encryption, in the Buffer menu, has Off-the-Record and FiSH in a window. The commands are here.

## Off-the-Record

For private chats with someone whose program has it too. `/otr init` starts it. Only the two of you can read what is said then, not the server or a bouncer.

To be sure who is there, compare a secret that only you both know:

    /otr authq Where did we meet? Paris

- **It is between two programs.** Your other devices on the same bouncer, and theirs, can't read what is said. They show only the encrypted text, or nothing.
- **Another key than before** is told to you. The other person may have a new computer, or it is someone else. Compare a secret again before you say anything important.
- **When someone changes their nick,** the encryption goes along. It ends if the new nick was somebody else's a moment ago. Nothing that you type is sent then until you choose what to do.
- **When it ends,** also because they closed their program, nothing is sent either until you type `/otr finish` to go on without it, or `/otr init` to start again. So nothing goes out unencrypted by accident. The same holds after you closed AppleCat during such a chat.
- **A message that can't be read** is told to you, and why. Often the chat isn't there any more on one side. Type `/otr init` to start again, and ask for it once more.

## FiSH

One key for everyone in a channel or private chat. `/setkey` sets it, and `/delkey` stops encrypting and forgets the key. When a key has several words, type the name of the channel or person before it: `/setkey #cats correct horse battery`. Tell others the key some other way than IRC. It is older and weaker than Off-the-Record: whoever gets the key can read everything, also what was said before.

## What AppleCat does with it

What is said there stays out of the history, logs, notifications and scripts, unless you choose otherwise. Only you can choose that. A script can't change those settings.

There are no reactions in encrypted chats, since servers would see them.

## Sending files

- **To the server:** with a server or bouncer that takes files, or an upload site of your own, paste or drop one, or use Upload file in the Buffer menu. Others get a link. Where and when a photo was taken, and with what, is removed from JPEG, PNG and GIF pictures first, and your own file stays as it is. A name with a date in it becomes `picture`. Other pictures and videos that tell such things can't be cleaned. AppleCat doesn't send them and says why. If you want to send one all the same, choose Upload file that was held back in the Buffer menu, or type `/upload -keep`. `/upload -keep FILE` sends any file as it is, and Settings, File transfers can turn all of this off. In an encrypted chat only the link is encrypted, and the site can see the file. AppleCat reminds you of that and asks first.
- **To a person (DCC):** the file goes straight to them, as it is. Each of you learns the other's address, and one of you must be able to accept connections. It isn't encrypted, unless you turn on Encrypt DCC files and chats you start under File transfers in Settings, and their client can do that too.

**Upload sites:** under File transfers, Uploads in Settings you choose where files go on networks that take none.

- catbox.moe takes any file and needs no key. What you send without a key can't be deleted later.
- imgbb.com takes only pictures, and needs the API key of your account there.
- For a server of your own, choose the program it runs and type its address: Zipline, Chibisafe, XBackBone, rustypaste, linx-server or 0x0.
- For any other site, choose Another. Many sites give you a ShareX file, which ends in `.sxcu`. Import a ShareX file fills in the page from it and says where your files will go. Nothing changes until you choose OK.

Your key is kept with your passwords and goes only to that site. "Always use my upload site, even if the server takes files" uses it on all networks. `/help upload` has the commands.

AppleCat asks before it takes a file, except from accounts that you trust. `/dcc trust ann` takes files of up to 1 GB from ann's account without asking, and `/dcc trust -remove ann` asks again.

## Direct chats

Chat directly (DCC), in the menu of a nick, is a chat that goes straight to the other person and not through the server. It goes on when the network is lost. You see each other's address.

- **To accept one:** type `/dcc chat ann`, or press Enter on it under File transfers and direct chats.
- **To encrypt it:** type `/dcc chat -secure ann`. Both of you are shown a fingerprint. If it is the same, nobody is in between.

## Who may connect to you

For a file or a direct chat, someone may have to connect to your computer. Only the address that the server shows for that person is let in. When it shows none, the first one to come is let in, and you are told from where. Someone who uses a bouncer comes from another address than the server shows. Then AppleCat tells you that they were turned away, and what to type to let that address in.
