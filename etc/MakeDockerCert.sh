#!/bin/bash

set -e

while [[ "$#" -gt 0 ]]
  do
    case $1 in
      -i|--ip) IP="$2"; shift;;
      -h|--host) HOST="$2"; shift;;
    esac
    shift
done

HOST=${HOST:-$(hostname)}
CN=${IP:-$HOST}

echo "Generating certificates for ${CN}"

CERTS_PATH=$(realpath "./certs")

mkdir -p "${CERTS_PATH}"
cd "${CERTS_PATH}"

openssl genrsa -out ca-key.pem 4096
openssl req -new -x509 -days 3650 -key ca-key.pem -sha256 -out ca.pem -subj "//CN=${CN}"
openssl genrsa -out server-key.pem 4096
openssl req -subj "//CN=${CN}" -sha256 -new -key server-key.pem -out server.csr

if [ -z "$IP" ]; then
  echo subjectAltName = DNS:"${HOST}",IP:127.0.0.1 > extfile.cnf
else
  echo subjectAltName = IP:"${IP}",IP:127.0.0.1 > extfile.cnf
fi

openssl x509 -req -days 3650 -sha256 -in server.csr -CA ca.pem -CAkey ca-key.pem -CAcreateserial -out server-cert.pem -extfile extfile.cnf

openssl genrsa -out key.pem 4096
openssl req -subj "//CN=client" -new -key key.pem -out client.csr
echo extendedKeyUsage = clientAuth > extfile-client.cnf
openssl x509 -req -days 3650 -sha256 -in client.csr -CA ca.pem -CAkey ca-key.pem -CAcreateserial -out cert.pem -extfile extfile-client.cnf
openssl pkcs12 -export -out cert.pfx -in cert.pem -inkey key.pem -certfile ca.pem -passout pass:

rm -v client.csr server.csr extfile.cnf extfile-client.cnf