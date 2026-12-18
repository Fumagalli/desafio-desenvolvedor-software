FROM docker:29-cli
RUN apk add --no-cache curl jq bash
COPY autoscaler.sh /autoscaler.sh
ENTRYPOINT ["bash", "/autoscaler.sh"]
