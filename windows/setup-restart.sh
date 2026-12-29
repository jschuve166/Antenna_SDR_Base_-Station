#!/bin/bash
# Run once in WSL, using the existing trusted SSH connection to this Pi.
set -eu
pi=jschuve@192.168.1.105
profile=$(powershell.exe -NoProfile -Command '$env:USERPROFILE' | tr -d '\r\n')
key="$(wslpath "$profile")/.ssh/station_restart"
mkdir -p "$(dirname "$key")"
if [ ! -f "$key" ]; then
    ssh-keygen.exe -q -t ed25519 -N "" -C station-restart -f "$(wslpath -w "$key")"
fi
# Pin the same Pi identity for Wi-Fi, direct Ethernet and USB.
hostkey=$(ssh -o StrictHostKeyChecking=yes -o BatchMode=yes "$pi" cat /etc/ssh/ssh_host_ed25519_key.pub)
printf 'station-pi %s\n' "$hostkey" > "$key.hosts"

# This key cannot open a shell. Only the literal restart request can reboot.
rule='restrict,command="case \"$SSH_ORIGINAL_COMMAND\" in restart-pi) exec /usr/bin/sudo -n /usr/bin/systemctl reboot ;; check) exec /usr/bin/sudo -n -l /usr/bin/systemctl reboot ;; *) exit 1 ;; esac"'
printf '%s %s\n' "$rule" "$(tr -d '\r\n' < "$key.pub")" |
    ssh -o StrictHostKeyChecking=yes -o BatchMode=yes "$pi" '
        read -r line || exit 1
        grep -Fxq "$line" ~/.ssh/authorized_keys || printf "%s\n" "$line" >> ~/.ssh/authorized_keys
    '
