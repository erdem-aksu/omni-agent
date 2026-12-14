#!/bin/bash

BASE_PATH=$(realpath "../")
SRC_PATH="${BASE_PATH}/certificates"

openssl req -x509 -newkey rsa:4096 -sha256 -nodes -keyout encryption-certificate.key -out encryption-certificate.crt -subj "//CN=OmniAgent Encryption Certificate" -days 3650
openssl pkcs12 -export -out encryption-certificate.pfx -inkey encryption-certificate.key -in encryption-certificate.crt -passout pass:

openssl req -x509 -newkey rsa:4096 -sha256 -nodes -keyout signing-certificate.key -out signing-certificate.crt -subj "//CN=OmniAgent Signing Certificate" -days 3650
openssl pkcs12 -export -out signing-certificate.pfx -inkey signing-certificate.key -in signing-certificate.crt -passout pass:

rm -f encryption-certificate.key signing-certificate.key encryption-certificate.crt signing-certificate.crt
mkdir -p "${SRC_PATH}"
mv -f encryption-certificate.pfx signing-certificate.pfx "${SRC_PATH}"
