# Encryption and files

## Off-the-Record

For private chats with someone whose program has it too. `/otr init` starts it. Only the two of you can read what is said then, not the server or a bouncer.

To be sure who is there, compare a secret that only you both know:

    /otr authq Where did we meet? Paris

## FiSH

One key for everyone in a channel or private chat. `/setkey` sets it. Tell others the key some other way than IRC. It is older and weaker than Off-the-Record: whoever gets the key can read everything, also what was said before.

## What AppleCat does with it

What is said there stays out of the history, logs, notifications and scripts, unless you choose otherwise.

## Sending files

- **To the server:** with a server or bouncer that takes files, paste or drop one, or use Upload file in the Conversation menu. Others get a link.
- **To a person (DCC):** the file goes straight to them. Each of you learns the other's address, and one of you must be able to accept connections. It isn't encrypted.

AppleCat asks before it takes a file from anyone.
