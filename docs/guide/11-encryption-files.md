# Encryption and files

Encryption, in the Buffer menu, has Off-the-Record and FiSH in a window. The commands are here.

## Off-the-Record

For private chats with someone whose program has it too. `/otr init` starts it. Only the two of you can read what is said then, not the server or a bouncer.

To be sure who is there, compare a secret that only you both know:

    /otr authq Where did we meet? Paris

- **It is between two programs.** Your other devices on the same bouncer, and theirs, can't read what is said. They show only the encrypted text, or nothing.
- **Another key than before** is told to you. The other person may have a new computer, or it is someone else. Compare a secret again before you say anything important.
- **When someone changes their nick,** the encryption goes along. It ends if the new nick was somebody else's a moment ago. Nothing that you type is sent then until you choose what to do.
- **When it ends,** also because they closed their program, nothing is sent either until you type `/otr finish` to go on without it, or `/otr init` to start again. So nothing goes out unencrypted by accident.

## FiSH

One key for everyone in a channel or private chat. `/setkey` sets it, and `/delkey` stops encrypting and forgets the key. Tell others the key some other way than IRC. It is older and weaker than Off-the-Record: whoever gets the key can read everything, also what was said before.

## What AppleCat does with it

What is said there stays out of the history, logs, notifications and scripts, unless you choose otherwise.

## Sending files

- **To the server:** with a server or bouncer that takes files, paste or drop one, or use Upload file in the Buffer menu. Others get a link. Where and when a photo was taken, and with what, is removed from JPEG and PNG pictures first, and your own file stays as it is. Other files that say where they were taken, such as videos, aren't sent this way. `/upload -keep FILE` sends one as it is, and Settings, File transfers can turn this off.
- **To a person (DCC):** the file goes straight to them, as it is. Each of you learns the other's address, and one of you must be able to accept connections. It isn't encrypted, unless you turn on Encrypt DCC files and chats you start under File transfers in Settings, and their client can do that too.

AppleCat asks before it takes a file, except from accounts that you trust. `/dcc trust ann` takes files of up to 1 GB from ann's account without asking, and `/dcc trust -remove ann` asks again.

## Direct chats

DCC chat, in the menu of a nick, is a chat that goes straight to the other person and not through the server. It goes on when the network is lost. You see each other's address.

- **To accept one:** type `/dcc chat ann`, or press Enter on it under File transfers and direct chats.
- **To encrypt it:** type `/dcc chat -secure ann`. Both of you are shown a fingerprint. If it is the same, nobody is in between.
